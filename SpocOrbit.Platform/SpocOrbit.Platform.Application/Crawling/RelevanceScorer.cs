using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>
/// DG-OFF-002: evidence-based topic relevance (no AI gateway). The score is the share of the website's topic keywords (taken from its name and
/// the saved business description) that appear in a page's title, meta description, headings or link anchors. The matched keywords are the
/// evidence and are stored with the page.
/// </summary>
public static class RelevanceScorer
{
    private static readonly Regex Word = new("[\\p{L}\\p{N}]{4,}", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    private static readonly HashSet<string> Stop = new(StringComparer.OrdinalIgnoreCase)
    {
        "with", "that", "this", "from", "your", "have", "will", "they", "their", "about", "which", "were", "been", "more", "than", "into",
        "company", "business", "services", "service", "website", "online", "provides", "offers", "solutions"
    };

    /// <summary>Distinct lowercase topic keywords (at most 30) from the website name and business description.</summary>
    public static IReadOnlyList<string> Keywords(string? businessDescription, string? websiteName)
    {
        var text = $"{websiteName} {businessDescription}";
        try
        {
            return Word.Matches(text).Select(m => m.Value.ToLowerInvariant()).Where(w => !Stop.Contains(w)).Distinct().Take(30).ToList();
        }
        catch (RegexMatchTimeoutException)
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>Score 0-100 and the matched keywords; null score when there are no keywords to compare with.</summary>
    public static (decimal? Score, IReadOnlyList<string> Matched) Score(IReadOnlyList<string> keywords, IEnumerable<string?> texts)
    {
        if (keywords.Count == 0) return (null, Array.Empty<string>());
        var haystack = string.Join(' ', texts.Where(t => !string.IsNullOrWhiteSpace(t))).ToLowerInvariant();
        var matched = keywords.Where(k => haystack.Contains(k, StringComparison.Ordinal)).ToList();
        return (Math.Round(matched.Count * 100m / keywords.Count, 2), matched);
    }
}
