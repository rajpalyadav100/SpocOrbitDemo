using System.Globalization;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Content;

// DG-ON-006: CONTENT-001..CONTENT-009. Every rule runs over pages whose main content is available (extraction Completed, not a redirect source and
// main text captured), so extraction failures, skipped and not-yet-re-extracted pages are never reported as thin or empty. Thresholds come from
// ContentAnalysisOptions per page type. Similarity findings are candidates for review, never a ranking penalty. No rule scores keyword density.

/// <summary>Static rule definitions. Code-defined and versioned: a change to a definition bumps <see cref="Version"/>.</summary>
public static class ContentRuleCatalog
{
    public const string Version = "1.0.0";
    private const string Quality = "Content Quality";
    private const string Duplication = "Duplication & Similarity";
    private const string Relevance = "Relevance";

    public static IReadOnlyList<ContentRuleDefinition> Definitions { get; } = new[]
    {
        Def("CONTENT-001", "Thin Content", "ThinContent", Quality, SeoSeverity.Error,
            "Pages whose main content is shorter than the threshold for their page type may not satisfy what visitors came for.",
            "Add more unique, valuable content that fully answers the visitor's question. Length alone is not the goal; usefulness is.", true),
        Def("CONTENT-002", "Similar Content (Candidate)", "SimilarContent", Duplication, SeoSeverity.Warning,
            "Pages with highly similar main content are candidates for review. This is not an automatic duplicate penalty.",
            "Review the similar pages and decide whether to consolidate, differentiate them, or use a canonical URL.", true),
        Def("CONTENT-003", "Low Content Depth", "LowContentDepth", Quality, SeoSeverity.Warning,
            "The page is short and has few sub-headings, which suggests limited coverage of its topic.",
            "Expand coverage with relevant sections and examples that serve the same visitor intent.", true),
        Def("CONTENT-004", "Content Relevance Gap", "ContentRelevanceGap", Relevance, SeoSeverity.Warning,
            "The page's primary target topic is not covered in its title, headings or main content.",
            "Align the content with the target topic and the visitor's intent by covering the subject naturally.", false),
        Def("CONTENT-005", "Missing Key Topics", "MissingKeyTopics", Relevance, SeoSeverity.Warning,
            "Some topics mapped to this page are not covered in its content.",
            "Cover the missing topics where they genuinely help the reader. Do not repeat terms to force them in.", false),
        Def("CONTENT-006", "Boilerplate Content", "BoilerplateContent", Quality, SeoSeverity.Info,
            "A large share of the main content is repeated on many other pages.",
            "Increase unique main content and keep repeated blocks outside the main content area.", true),
        Def("CONTENT-007", "Outdated Content", "OutdatedContent", Quality, SeoSeverity.Info,
            "The newest date signal on the page is older than the configured age, so the information may be out of date.",
            "Review the page and update it with current information, then refresh its modified date.", true),
        Def("CONTENT-008", "Incomplete Page Content", "IncompletePageContent", Quality, SeoSeverity.Warning,
            "The page is missing content elements expected for its page type.",
            "Add the missing elements, such as a main heading and the supporting content blocks for this page type.", false),
        Def("CONTENT-009", "Duplicate Main Content", "DuplicateMainContent", Duplication, SeoSeverity.Error,
            "Several pages have identical normalized main content.",
            "Consolidate the pages, rewrite them with unique value, or point duplicates to one canonical URL.", false)
    };

    public static ContentRuleDefinition? Find(string ruleCode) =>
        Definitions.FirstOrDefault(d => d.RuleCode.Equals(ruleCode, StringComparison.OrdinalIgnoreCase));

    private static ContentRuleDefinition Def(string code, string name, string kind, string category, SeoSeverity severity, string description,
        string recommendation, bool guidance) =>
        new(code, name, kind, category, severity, Version, description, recommendation, guidance);
}

internal static class ContentRuleHelpers
{
    internal static IEnumerable<ContentFinding> Where(ContentAuditContext audit, Func<ContentPage, (string Evidence, string? Actual, string? Expected)?> check)
    {
        foreach (var p in audit.Analyzable)
        {
            if (check(p) is { } hit) yield return new ContentFinding(p.CrawlPageId, p.Url, hit.Evidence, hit.Actual, hit.Expected);
        }
    }

    internal static string Percent(double ratio) => (ratio * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    /// <summary>True when every token of the topic appears in the page's title, headings or main text (language-agnostic, order-independent).</summary>
    internal static bool Covers(ContentPage page, HashSet<string> pageTokens, string topic)
    {
        var tokens = ContentText.Tokens(topic);
        return tokens.Count > 0 && tokens.All(pageTokens.Contains);
    }

    internal static HashSet<string> PageTokens(ContentPage p) =>
        ContentText.Tokens(string.Join('\n', new[] { p.Title ?? string.Empty }.Concat(p.Headings.Select(h => h.Text)).Append(p.MainText ?? string.Empty)))
            .ToHashSet(StringComparer.Ordinal);
}

public sealed class ThinContentRule : IContentRule
{
    public string RuleCode => "CONTENT-001";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit) =>
        ContentRuleHelpers.Where(audit, p =>
        {
            var thin = audit.Options.For(p.PageType).ThinWords;
            var words = p.WordCount;
            return thin > 0 && words < thin
                ? ($"{words} words (below the {thin}-word threshold for {p.PageType} pages)", $"{words} words", $"At least {thin} words")
                : null;
        });
}

public sealed class SimilarContentRule : IContentRule
{
    public string RuleCode => "CONTENT-002";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit)
    {
        // One finding per page, naming its most similar partner. Each pair was produced once, so there is no mirrored duplicate.
        var best = new Dictionary<Guid, (string Url, string Related, Guid RelatedId, double Score)>();
        void Offer(Guid id, string url, string related, Guid relatedId, double score)
        {
            if (!best.TryGetValue(id, out var cur) || score > cur.Score) best[id] = (url, related, relatedId, score);
        }
        foreach (var pair in audit.Similarity.Pairs)
        {
            Offer(pair.PrimaryPageId, pair.PrimaryUrl, pair.SimilarUrl, pair.SimilarPageId, pair.Score);
            Offer(pair.SimilarPageId, pair.SimilarUrl, pair.PrimaryUrl, pair.PrimaryPageId, pair.Score);
        }

        foreach (var (id, hit) in best)
        {
            var pct = ContentRuleHelpers.Percent(hit.Score);
            yield return new ContentFinding(id, hit.Url, $"{pct} similarity with {hit.Related}", pct, "Substantially unique main content", hit.Score, hit.Related, hit.RelatedId);
        }
    }
}

public sealed class LowContentDepthRule : IContentRule
{
    public string RuleCode => "CONTENT-003";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit) =>
        ContentRuleHelpers.Where(audit, p =>
        {
            var t = audit.Options.For(p.PageType);
            var words = p.WordCount;
            if (t.DepthWords <= 0 || words < t.ThinWords) return null; // thin pages are CONTENT-001, not double-reported here
            var sub = p.SubheadingCount;
            return words < t.DepthWords && sub < t.MinSubheadings
                ? ($"{words} words and {sub} sub-heading(s); expected at least {t.DepthWords} words or {t.MinSubheadings} sub-heading(s)",
                    $"{words} words, {sub} sub-heading(s)", $"{t.DepthWords}+ words or {t.MinSubheadings}+ sub-heading(s)")
                : null;
        });
}

public sealed class ContentRelevanceGapRule : IContentRule
{
    public string RuleCode => "CONTENT-004";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit)
    {
        if (!audit.RelevanceAvailable) yield break; // no mapped target context: analysis unavailable, never a guess
        foreach (var p in audit.Analyzable)
        {
            if (!audit.Targets.TryGetValue(p.CrawlPageId, out var target)) continue;
            var primary = target.Topics[0];
            if (ContentRuleHelpers.Covers(p, ContentRuleHelpers.PageTokens(p), primary)) continue;
            yield return new ContentFinding(p.CrawlPageId, p.Url, $"Target topic '{primary}' is not covered in the title, headings or main content", null, primary);
        }
    }
}

public sealed class MissingKeyTopicsRule : IContentRule
{
    private const int MaxListed = 10;

    public string RuleCode => "CONTENT-005";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit)
    {
        if (!audit.RelevanceAvailable) yield break;
        foreach (var p in audit.Analyzable)
        {
            if (!audit.Targets.TryGetValue(p.CrawlPageId, out var target)) continue;
            var tokens = ContentRuleHelpers.PageTokens(p);
            var missing = target.Topics.Skip(1).Where(t => !ContentRuleHelpers.Covers(p, tokens, t)).Take(MaxListed).ToList();
            if (missing.Count == 0) continue;
            var list = string.Join(", ", missing);
            yield return new ContentFinding(p.CrawlPageId, p.Url, $"Missing topic(s): {list}", null, list);
        }
    }
}

public sealed class BoilerplateContentRule : IContentRule
{
    public string RuleCode => "CONTENT-006";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit)
    {
        foreach (var p in audit.Analyzable)
        {
            if (!audit.Boilerplate.TryGetValue(p.CrawlPageId, out var info)) continue;
            if (info.Ratio <= audit.Options.BoilerplateRatioThreshold || info.RepeatedParagraphs == 0) continue;
            var pct = ContentRuleHelpers.Percent(info.Ratio);
            yield return new ContentFinding(p.CrawlPageId, p.Url,
                $"{pct} of the main content ({info.RepeatedParagraphs} of {info.TotalParagraphs} blocks) is repeated across other pages", pct,
                $"At most {ContentRuleHelpers.Percent(audit.Options.BoilerplateRatioThreshold)} repeated content");
        }
    }
}

public sealed class OutdatedContentRule : IContentRule
{
    public string RuleCode => "CONTENT-007";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit) =>
        ContentRuleHelpers.Where(audit, p =>
        {
            // Only an available date signal is judged: a page without one is "unknown", not "outdated".
            if (p.DateSignal is not { } date) return null;
            var cutoff = audit.Now.AddMonths(-Math.Max(1, audit.Options.OutdatedMonths));
            if (date >= cutoff) return null;
            var months = (int)((audit.Now - date).TotalDays / 30.4375);
            return ($"Last updated {months} months ago ({date:yyyy-MM-dd})", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                $"Updated within {audit.Options.OutdatedMonths} months");
        });
}

public sealed class IncompletePageContentRule : IContentRule
{
    public string RuleCode => "CONTENT-008";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit) =>
        ContentRuleHelpers.Where(audit, p =>
        {
            var t = audit.Options.For(p.PageType);
            var missing = new List<string>();
            if (t.RequireH1 && !p.HasH1) missing.Add("a main (H1) heading");
            if (t.MinParagraphs > 0 && p.Paragraphs.Count < t.MinParagraphs)
                missing.Add($"at least {t.MinParagraphs} content block(s) (found {p.Paragraphs.Count})");
            return missing.Count == 0 ? null : ($"A {p.PageType} page is missing: {string.Join("; ", missing)}", null, string.Join("; ", missing));
        });
}

public sealed class DuplicateMainContentRule : IContentRule
{
    public string RuleCode => "CONTENT-009";

    public IEnumerable<ContentFinding> Evaluate(ContentAuditContext audit)
    {
        foreach (var group in audit.Similarity.ExactGroups)
        {
            foreach (var p in group)
            {
                var other = group.First(x => x.CrawlPageId != p.CrawlPageId);
                yield return new ContentFinding(p.CrawlPageId, p.Url,
                    $"Main content is identical to {group.Count - 1} other page(s), for example {other.Url}", "100.0%", "Unique main content", 1.0, other.Url, other.CrawlPageId);
            }
        }
    }
}
