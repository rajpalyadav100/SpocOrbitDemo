using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Recommendations;

/// <summary>
/// BE-ON-011.1: deterministic mapping from existing SEO finding rule codes (and their severity) to recommendation type, priority, text and fingerprint.
/// Pure: no AI, no I/O. Rule codes that have no mapping produce no recommendation (they are counted, not invented).
/// </summary>
public static class RecommendationRuleMapper
{
    /// <summary>The recommendation type that addresses a finding rule, or null when the rule has no mapped recommendation.</summary>
    public static RecommendationType? TypeFor(string ruleCode)
    {
        var code = (ruleCode ?? string.Empty).Trim().ToUpperInvariant();
        if (code.StartsWith("SEO_TITLE", StringComparison.Ordinal) || code.StartsWith("SEO_META_DESC", StringComparison.Ordinal)) return RecommendationType.TitleMeta;
        if (code.StartsWith("SEO_H1", StringComparison.Ordinal)) return RecommendationType.HeadingOutline;
        if (code.StartsWith("CONTENT-", StringComparison.Ordinal)) return RecommendationType.ContentBrief;
        if (code == "SEO_NO_INTERNAL_LINKS" || code.StartsWith("LINK-", StringComparison.Ordinal)) return RecommendationType.InternalLinks;
        if (code == "SEO_STRUCTURED_DATA_MISSING") return RecommendationType.FaqIdeas;
        return null;
    }

    /// <summary>Existing severity scale (0 Info, 1 Warning, 2 Error) mapped to a priority; there is no separate priority concept in the repo.</summary>
    public static RecommendationPriority PriorityFor(int severity) =>
        severity >= 2 ? RecommendationPriority.High : severity == 1 ? RecommendationPriority.Medium : RecommendationPriority.Low;

    /// <summary>Stable idempotency key of one rule-based recommendation: one per website, crawl, page and type.</summary>
    public static byte[] Fingerprint(Guid websiteId, Guid crawlJobId, string pageUrl, RecommendationType type) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"{websiteId:N}|{crawlJobId:N}|{(pageUrl ?? string.Empty).Trim().ToLowerInvariant()}|{type}"));

    /// <summary>Title, description and suggested action for a rule-based recommendation. Generic, factual wording: no invented numbers or copy.</summary>
    public static (string Title, string Description, string SuggestedAction) Describe(RecommendationType type, string? findingDescription) => type switch
    {
        RecommendationType.TitleMeta => ("Improve the page title and meta description",
            Compose("The page title or meta description does not meet on-page SEO guidance.", findingDescription),
            "Write a unique, descriptive title that leads with the primary topic, and a meta description that summarizes the page and invites the click, both within the recommended length."),
        RecommendationType.HeadingOutline => ("Improve the heading structure",
            Compose("The page heading structure does not meet on-page SEO guidance.", findingDescription),
            "Use a single, descriptive H1 and organize the content under logical H2/H3 headings."),
        RecommendationType.ContentBrief => ("Strengthen the page content",
            Compose("The page content was flagged by a content-quality check.", findingDescription),
            "Review the page against its target topic and add the missing sections, depth or supporting detail."),
        RecommendationType.InternalLinks => ("Add relevant internal links",
            Compose("The page has weak internal linking.", findingDescription),
            "Link to related pages with descriptive anchor text, and link to this page from relevant pages."),
        RecommendationType.FaqIdeas => ("Add FAQ content",
            Compose("The page has no structured data.", findingDescription),
            "Add a short FAQ section answering common questions on the topic, and consider marking it up with FAQ structured data."),
        _ => ("Review the page", Compose("The page was flagged for review.", findingDescription), "Review the page against its SEO issues and improve it.")
    };

    /// <summary>
    /// GAP-31: factual expected-impact text from the highest linked finding severity and the number of audit pages with the same rule (no promised
    /// numbers). Null when there is no linked finding, so the UI shows no impact field.
    /// </summary>
    public static string? ExpectedImpact(int? severity, int? affectedPageCount)
    {
        if (severity is null) return null;
        var text = PriorityFor(severity.Value) switch
        {
            RecommendationPriority.High => "High impact: resolves an error-level SEO issue on this page.",
            RecommendationPriority.Medium => "Medium impact: resolves a warning-level SEO issue on this page.",
            _ => "Low impact: resolves an informational SEO issue on this page."
        };
        return affectedPageCount is > 1 ? $"{text} The same issue affects {affectedPageCount} pages in this audit." : text;
    }

    private static string Compose(string lead, string? finding) =>
        string.IsNullOrWhiteSpace(finding) ? lead : $"{lead} {finding.Trim()}";
}
