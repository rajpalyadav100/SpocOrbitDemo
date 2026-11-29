using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Application.Configuration;

namespace SpocOrbit.Platform.Application.Seo.Content;

/// <summary>
/// DG-ON-006: similarity candidates inside ONE audit of ONE website (callers pass only that audit's pages). Identical content is found by hash;
/// near-duplicates by Jaccard similarity of word (or, for space-less scripts, character) shingles. Candidates are found by bucketing on the smallest
/// shingle hashes, so the audit is never compared all-against-all. Pure and deterministic. A result is a candidate for review, never a penalty.
/// </summary>
public static class ContentSimilarity
{
    private const int ShingleSize = 3;
    private const int SketchSize = 4096;
    private const int BucketKeys = 8;
    private const int MaxBucketSize = 200;

    public static SimilarityResult Analyze(IReadOnlyList<ContentPage> pages, ContentAnalysisOptions options)
    {
        var eligible = pages
            .Where(p => p.ContentAvailable && p.WordCount >= options.MinWordsForSimilarity)
            .OrderBy(p => p.Url, StringComparer.Ordinal).ThenBy(p => p.CrawlPageId)
            .ToList();

        var exactGroups = eligible.GroupBy(p => p.ContentHash).Where(g => g.Count() > 1).Select(g => (IReadOnlyList<ContentPage>)g.ToList()).ToList();

        var sketches = eligible.Select(p => ContentText.Shingles(ContentText.Tokens(p.MainText), ShingleSize, SketchSize)).ToList();
        var buckets = new Dictionary<ulong, List<int>>();
        for (var i = 0; i < eligible.Count; i++)
        {
            foreach (var key in sketches[i].Take(BucketKeys))
            {
                if (!buckets.TryGetValue(key, out var list)) buckets[key] = list = new List<int>();
                list.Add(i);
            }
        }

        var candidates = new HashSet<(int, int)>();
        foreach (var members in buckets.Values.Where(m => m.Count is > 1 and <= MaxBucketSize))
        {
            for (var a = 0; a < members.Count; a++)
            {
                for (var b = a + 1; b < members.Count; b++) candidates.Add((members[a], members[b]));
            }
        }

        var pairs = new List<SimilarityPair>();
        foreach (var (i, j) in candidates)
        {
            if (eligible[i].ContentHash == eligible[j].ContentHash) continue; // identical: reported as an exact group
            var score = ContentText.Jaccard(sketches[i], sketches[j]);
            if (score < options.NearDuplicateThreshold) continue;
            pairs.Add(new SimilarityPair(eligible[i].CrawlPageId, eligible[i].Url, eligible[j].CrawlPageId, eligible[j].Url, Math.Round(score, 4)));
        }

        var kept = pairs
            .OrderByDescending(p => p.Score).ThenBy(p => p.PrimaryUrl, StringComparer.Ordinal).ThenBy(p => p.SimilarUrl, StringComparer.Ordinal)
            .Take(Math.Max(0, options.MaxSimilarityPairs))
            .ToList();

        return new SimilarityResult(exactGroups, kept, BuildGroups(exactGroups, kept));
    }

    /// <summary>Connected components over exact groups and near pairs; the group id is derived from the smallest member id, so reruns agree.</summary>
    private static IReadOnlyDictionary<Guid, Guid> BuildGroups(IReadOnlyList<IReadOnlyList<ContentPage>> exact, IReadOnlyList<SimilarityPair> pairs)
    {
        var parent = new Dictionary<Guid, Guid>();
        Guid Find(Guid x)
        {
            if (!parent.TryGetValue(x, out var p)) { parent[x] = x; return x; }
            if (p == x) return x;
            var root = Find(p);
            parent[x] = root;
            return root;
        }
        void Union(Guid a, Guid b)
        {
            var ra = Find(a);
            var rb = Find(b);
            if (ra != rb) parent[ra] = rb;
        }

        foreach (var g in exact)
        {
            for (var i = 1; i < g.Count; i++) Union(g[0].CrawlPageId, g[i].CrawlPageId);
        }
        foreach (var p in pairs) Union(p.PrimaryPageId, p.SimilarPageId);

        var members = parent.Keys.ToList().GroupBy(Find).ToDictionary(g => g.Key, g => g.Min());
        var result = new Dictionary<Guid, Guid>();
        foreach (var id in parent.Keys.ToList())
        {
            var min = members[Find(id)];
            result[id] = new Guid(MD5.HashData(Encoding.UTF8.GetBytes($"content-sim|{min:N}")));
        }
        return result;
    }
}

/// <summary>DG-ON-006: repeated-paragraph boilerplate inside main content. A paragraph that appears on a large share of the audit's pages is
/// boilerplate; a page's ratio is the share of its characters made of such paragraphs. Needs a minimum number of pages to be meaningful.</summary>
public static class ContentBoilerplate
{
    public static IReadOnlyDictionary<Guid, BoilerplateInfo> Analyze(IReadOnlyList<ContentPage> pages, ContentAnalysisOptions options)
    {
        var result = new Dictionary<Guid, BoilerplateInfo>();
        if (pages.Count < Math.Max(2, options.BoilerplateMinPages)) return result;

        var frequency = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var p in pages)
        {
            foreach (var para in p.Paragraphs.Where(x => x.Length >= options.BoilerplateMinParagraphChars).Select(ContentText.Normalize).Distinct())
            {
                frequency[para] = frequency.GetValueOrDefault(para) + 1;
            }
        }

        var minPages = Math.Max(2, (int)Math.Ceiling(options.BoilerplatePageShare * pages.Count));
        foreach (var p in pages)
        {
            var total = p.Paragraphs.Sum(x => x.Length);
            if (total == 0) continue;
            var repeated = p.Paragraphs.Where(x => x.Length >= options.BoilerplateMinParagraphChars
                                                   && frequency.GetValueOrDefault(ContentText.Normalize(x)) >= minPages).ToList();
            var ratio = Math.Round((double)repeated.Sum(x => x.Length) / total, 4);
            result[p.CrawlPageId] = new BoilerplateInfo(ratio, repeated.Count, p.Paragraphs.Count, repeated.FirstOrDefault());
        }
        return result;
    }
}
