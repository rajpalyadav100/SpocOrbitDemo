using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Seo.Content;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Cannibalization;

/// <summary>An active keyword mapping, reduced to what detection needs.</summary>
public sealed record MappingInput(Guid MappingId, Guid KeywordId, string Keyword, string PageUrl, string MappingType, string? Intent);

/// <summary>Content signals of a crawled page (reused from the audit's page facts). Any value may be missing.</summary>
public sealed record PageSignals(string Url, string? Title, string? H1, IReadOnlyList<string> Headings, string? PageType, int WordCount,
    string? CanonicalUrl, string? MainText);

/// <summary>A detected candidate with its explanation. Always a candidate for review, never a diagnosis.</summary>
public sealed record DetectedCandidate(
    Guid KeywordId,
    string Keyword,
    string Fingerprint,
    CannibalizationImpact Impact,
    SearchIntent? Intent,
    double? Similarity,
    int PageCount,
    string Reason,
    string RecommendedAction,
    CannibalizationEvidenceDto Evidence);

/// <summary>
/// BE-ON-010.3/.4/.6: detects potential keyword cannibalization. Several pages mapped to one keyword are only the starting point: a candidate is
/// explained by independent signals (duplicate primary, shared search intent, content overlap reused from DG-ON-006 shingles, title/heading overlap and,
/// only when an authorized provider supplied it, several URLs ranking for the keyword). No keyword-density rule is used, nothing is merged or changed, and
/// every result carries the heuristic's limitations. Pure and deterministic.
/// </summary>
public static class CannibalizationEngine
{
    public const string Limitations =
        "Potential candidate identified by heuristics (keyword mapping, search-intent cues, content overlap and title/heading wording). It is not a confirmed " +
        "ranking problem or penalty. Search intent is inferred from wording and may be wrong; content similarity compares extracted main text only; ranking " +
        "signals are used only when an authorized provider supplies them. Review the pages before changing anything.";

    private const int ShingleSize = 3;
    private const int SketchSize = 4096;

    public static IReadOnlyList<DetectedCandidate> Detect(
        IReadOnlyList<MappingInput> mappings,
        IReadOnlyDictionary<string, PageSignals> pagesByKey,
        IReadOnlyDictionary<string, KeywordMetricsDto> metricsByKeyword,
        CannibalizationOptions options)
    {
        var results = new List<DetectedCandidate>();

        foreach (var group in mappings.GroupBy(m => m.KeywordId).OrderBy(g => g.First().Keyword, StringComparer.OrdinalIgnoreCase).ThenBy(g => g.Key))
        {
            // One entry per page; a page mapped both ways counts as Primary.
            var entries = group
                .GroupBy(m => KeywordUrl.Key(m.PageUrl))
                .Select(g => g.OrderBy(m => m.MappingType == nameof(KeywordMappingType.Primary) ? 0 : 1).First())
                .OrderBy(m => KeywordUrl.Key(m.PageUrl), StringComparer.Ordinal)
                .Take(Math.Max(2, options.MaxPagesPerKeyword))
                .ToList();

            var primaryCount = entries.Count(e => e.MappingType == nameof(KeywordMappingType.Primary));
            if (entries.Count < 2 || primaryCount == 0) continue;

            var candidate = Analyze(group.First().Keyword, group.Key, entries, pagesByKey, metricsByKeyword, options, primaryCount);
            if (candidate is not null) results.Add(candidate);
        }

        return results
            .OrderByDescending(c => c.Impact)
            .ThenByDescending(c => c.Similarity ?? -1)
            .ThenBy(c => c.Keyword, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Fingerprint, StringComparer.Ordinal)
            .Take(Math.Max(1, options.MaxCandidates))
            .ToList();
    }

    private static DetectedCandidate? Analyze(string keyword, Guid keywordId, List<MappingInput> entries,
        IReadOnlyDictionary<string, PageSignals> pagesByKey, IReadOnlyDictionary<string, KeywordMetricsDto> metricsByKeyword,
        CannibalizationOptions options, int primaryCount)
    {
        var pageKeys = entries.Select(e => KeywordUrl.Key(e.PageUrl)).ToList();
        var signalsByPage = pageKeys.Select(k => pagesByKey.TryGetValue(k, out var p) ? p : null).ToList();

        // 1) Intent per page: the explicit mapping intent wins, otherwise the heuristic classifier (null when unsure).
        var intents = entries.Select((e, i) =>
        {
            if (Enum.TryParse<SearchIntent>(e.Intent, true, out var explicitIntent)) return (SearchIntent?)explicitIntent;
            var p = signalsByPage[i];
            return SearchIntentClassifier.Classify(keyword, e.PageUrl, p?.Title, p?.H1, p?.PageType);
        }).ToList();

        var signals = new List<EvidenceSignalDto>();

        // Keyword duplication (starting point only).
        if (primaryCount >= 2)
        {
            signals.Add(new EvidenceSignalDto("DUPLICATE_PRIMARY", true, 2,
                $"{primaryCount} pages use \"{keyword}\" as their primary keyword."));
        }
        else
        {
            signals.Add(new EvidenceSignalDto("PRIMARY_SECONDARY_OVERLAP", true, 1,
                $"One page targets \"{keyword}\" as primary while {entries.Count - 1} other page(s) list it as a secondary keyword."));
        }

        // 2) Search intent.
        var known = intents.Where(i => i.HasValue).Select(i => i!.Value).ToList();
        var sharedIntent = known.Count == entries.Count && known.Distinct().Count() == 1;
        if (sharedIntent)
        {
            signals.Add(new EvidenceSignalDto("SHARED_INTENT", true, 1, $"All pages appear to serve {known[0]} intent."));
        }
        else if (known.Count == 0)
        {
            signals.Add(new EvidenceSignalDto("SHARED_INTENT", false, 0, "Search intent could not be classified for these pages."));
        }
        else if (known.Count == entries.Count)
        {
            signals.Add(new EvidenceSignalDto("SHARED_INTENT", false, 0,
                $"Pages appear to serve different intents ({string.Join(", ", known.Distinct().OrderBy(i => (int)i))})."));
        }
        else
        {
            signals.Add(new EvidenceSignalDto("SHARED_INTENT", false, 0, "Search intent is only available for some of the pages."));
        }

        // 3) Content overlap (shingle similarity of the extracted main text, same method as DG-ON-006).
        var pairs = new List<EvidencePairDto>();
        double? maxSimilarity = null;
        var sketches = signalsByPage.Select(p => p is { MainText: not null } && p.WordCount >= options.MinWordsForSimilarity
            ? ContentText.Shingles(ContentText.Tokens(p.MainText), ShingleSize, SketchSize)
            : null).ToList();
        for (var i = 0; i < entries.Count; i++)
        {
            for (var j = i + 1; j < entries.Count; j++)
            {
                double? sim = sketches[i] is not null && sketches[j] is not null ? Math.Round(ContentText.Jaccard(sketches[i]!, sketches[j]!), 4) : null;
                pairs.Add(new EvidencePairDto(entries[i].PageUrl, entries[j].PageUrl, sim));
                if (sim.HasValue && (!maxSimilarity.HasValue || sim > maxSimilarity)) maxSimilarity = sim;
            }
        }
        var overlap = maxSimilarity.HasValue && maxSimilarity >= options.ContentSimilarityThreshold;
        signals.Add(maxSimilarity.HasValue
            ? new EvidenceSignalDto("CONTENT_OVERLAP", overlap, overlap ? 2 : 0,
                overlap ? $"Main content overlaps by up to {Percent(maxSimilarity.Value)} (threshold {Percent(options.ContentSimilarityThreshold)})."
                        : $"Highest main-content overlap is {Percent(maxSimilarity.Value)}, below the {Percent(options.ContentSimilarityThreshold)} threshold.")
            : new EvidenceSignalDto("CONTENT_OVERLAP", false, 0, "Extracted main content is not available for enough pages to compare."));

        // 4) Titles and headings that target the keyword phrase.
        var tokens = ContentText.Tokens(keyword);
        var targeting = tokens.Count == 0 ? 0 : signalsByPage.Count(p => p is not null && Targets(p, tokens));
        var titleOverlap = targeting >= 2;
        signals.Add(new EvidenceSignalDto("TITLE_HEADING_OVERLAP", titleOverlap, titleOverlap ? 1 : 0,
            titleOverlap ? $"{targeting} pages use the keyword's words in their title or headings."
                         : "Titles and headings do not both target the keyword's words."));

        // 5) Rank data: only when an authorized provider supplied ranking URLs.
        if (metricsByKeyword.TryGetValue(keyword, out var metrics) && metrics.Available && metrics.RankingUrls.Count > 0)
        {
            var ranking = metrics.RankingUrls.Select(KeywordUrl.Key).Where(k => pageKeys.Contains(k)).Distinct().Count();
            var multi = ranking >= 2;
            signals.Add(new EvidenceSignalDto("MULTIPLE_RANKING_URLS", multi, multi ? 2 : 0,
                multi ? $"{ranking} of these pages appear in ranking data for the keyword (source: {metrics.Source ?? "provider"})."
                      : "Ranking data does not show several of these pages competing."));
        }
        else
        {
            signals.Add(new EvidenceSignalDto("MULTIPLE_RANKING_URLS", false, 0, "No ranking data from an authorized provider is available."));
        }

        // Duplicate primaries are always candidates; a primary/secondary overlap needs at least one supporting signal.
        var supporting = signals.Any(s => s.Detected && s.Code is "SHARED_INTENT" or "CONTENT_OVERLAP" or "TITLE_HEADING_OVERLAP" or "MULTIPLE_RANKING_URLS");
        if (primaryCount < 2 && !supporting) return null;

        var score = signals.Where(s => s.Detected).Sum(s => s.Weight);
        var impact = score >= options.HighImpactScore ? CannibalizationImpact.High
            : score >= options.MediumImpactScore ? CannibalizationImpact.Medium
            : CannibalizationImpact.Low;

        var pages = entries.Select((e, i) => new EvidencePageDto(
            e.PageUrl, e.MappingType, intents[i]?.ToString(), signalsByPage[i]?.Title, signalsByPage[i]?.H1, signalsByPage[i]?.PageType,
            signalsByPage[i]?.WordCount, signalsByPage[i]?.CanonicalUrl)).ToList();

        var recommendations = Recommend(keyword, entries, pages, signals, known, sharedIntent, overlap, maxSimilarity, titleOverlap, primaryCount);
        var candidateIntent = known.Count == 0 ? (SearchIntent?)null
            : known.GroupBy(i => i).OrderByDescending(g => g.Count()).ThenBy(g => (int)g.Key).First().Key;

        var detected = signals.Where(s => s.Detected).Select(s => s.Detail).ToList();
        var reason = $"{entries.Count} pages are mapped to \"{keyword}\" ({primaryCount} as primary). Supporting signals: {string.Join(" ", detected)}";

        return new DetectedCandidate(
            keywordId, keyword, Fingerprint(keywordId, pageKeys), impact, candidateIntent, maxSimilarity, entries.Count, Truncate(reason, 1000),
            Truncate(recommendations[0].Text, 1000),
            new CannibalizationEvidenceDto(keyword, signals, pages, pairs, recommendations, Limitations));
    }

    private static List<RecommendationDto> Recommend(string keyword, List<MappingInput> entries, List<EvidencePageDto> pages,
        List<EvidenceSignalDto> signals, List<SearchIntent> known, bool sharedIntent, bool overlap, double? similarity, bool titleOverlap, int primaryCount)
    {
        var list = new List<RecommendationDto>();
        var urls = entries.Select(e => e.PageUrl).ToList();

        if (primaryCount >= 2)
        {
            list.Add(new RecommendationDto("KEEP_ONE_PRIMARY",
                $"Keep one page as the primary target for \"{keyword}\" and map the other page(s) to a different keyword or to this one as secondary.",
                new[] { $"Primary on: {string.Join(", ", entries.Where(e => e.MappingType == nameof(KeywordMappingType.Primary)).Select(e => e.PageUrl))}" }));
        }

        if (known.Count == entries.Count && !sharedIntent)
        {
            list.Add(new RecommendationDto("DIFFERENTIATE_INTENT",
                "The pages appear to serve different search intents; make that distinction clear in their titles, headings and content so each answers one intent.",
                new[] { signals.First(s => s.Code == "SHARED_INTENT").Detail }));
        }
        else if (sharedIntent && !overlap)
        {
            list.Add(new RecommendationDto("DIFFERENTIATE_INTENT",
                "The pages share one search intent without heavy content overlap; differentiate their content (angle, audience, depth) so they do not compete for the same query.",
                new[] { signals.First(s => s.Code == "SHARED_INTENT").Detail }));
        }

        if (sharedIntent && overlap)
        {
            list.Add(new RecommendationDto("CONSIDER_CONSOLIDATION",
                "The pages serve the same intent and their content overlaps substantially; consider consolidating them after reviewing traffic, links and conversions. Nothing is merged automatically.",
                new[] { signals.First(s => s.Code == "SHARED_INTENT").Detail, signals.First(s => s.Code == "CONTENT_OVERLAP").Detail }));
        }

        if (overlap)
        {
            var canonicals = pages.Select(p => $"{p.Url} -> {(string.IsNullOrWhiteSpace(p.CanonicalUrl) ? "no canonical" : p.CanonicalUrl)}").ToList();
            list.Add(new RecommendationDto("REVIEW_CANONICAL",
                "Because the content overlaps, review the canonical configuration of these pages. No canonical is changed automatically.", canonicals));
        }

        if (titleOverlap)
        {
            list.Add(new RecommendationDto("CLARIFY_TOPIC_TARGETING",
                "Update page titles and headings so each page clearly states its own topic and does not repeat the same keyword phrase.",
                pages.Where(p => p.Title is not null).Select(p => $"{p.Url}: {p.Title}").DefaultIfEmpty(signals.First(s => s.Code == "TITLE_HEADING_OVERLAP").Detail).ToList()));
        }

        if (list.Count == 0)
        {
            list.Add(new RecommendationDto("REVIEW_TARGETING",
                $"Review whether each page needs to target \"{keyword}\"; keep the page that best answers the query as the primary target and give the other page(s) a distinct keyword.",
                urls));
        }

        return list;
    }

    private static bool Targets(PageSignals page, IReadOnlyList<string> keywordTokens)
    {
        var text = ContentText.Tokens($"{page.Title} {page.H1} {string.Join(' ', page.Headings)}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        return keywordTokens.All(text.Contains);
    }

    private static string Fingerprint(Guid keywordId, IReadOnlyList<string> pageKeys)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{keywordId:N}|{string.Join('|', pageKeys)}"));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string Percent(double value) => (value * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
