using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>
/// Include/exclude URL patterns used by the On-Page crawler (DG-ON-017). A pattern with "*" is a glob; otherwise it is a
/// case-insensitive substring. Regexes are time-boxed. Moved out of the removed Off-Page discovery policy (OFF-REMOVE-001).
/// </summary>
public sealed class UrlPatternSet
{
    /// <summary>Longest accepted single pattern (characters), enforced when crawl settings are saved.</summary>
    public const int MaxPatternLength = 200;

    private readonly IReadOnlyList<Regex> _patterns;

    public UrlPatternSet(IEnumerable<string> patterns) =>
        _patterns = patterns
            .Select(p => new Regex(Regex.Escape(p).Replace("\\*", ".*"),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromMilliseconds(100)))
            .ToList();

    /// <summary>True when no pattern was configured.</summary>
    public bool IsEmpty => _patterns.Count == 0;

    /// <summary>True when any pattern matches the URL; a pathological (timed-out) match counts as no match.</summary>
    public bool IsMatch(string url)
    {
        foreach (var p in _patterns)
        {
            try { if (p.IsMatch(url)) return true; }
            catch (RegexMatchTimeoutException) { /* treat a pathological match as no match */ }
        }
        return false;
    }
}
