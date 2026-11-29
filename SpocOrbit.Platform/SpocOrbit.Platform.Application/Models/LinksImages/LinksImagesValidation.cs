using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Models.LinksImages;

/// <summary>DG-ON-007: shared request-validation predicates of the Links &amp; Images queries (allow-lists for every filter and sort field).</summary>
public static class LinksImagesValidation
{
    public static readonly string[] Severities = { "Error", "Warning", "Info" };
    public static readonly string[] IssueStatuses = { "Open", "InReview", "Accepted", "Ignored", "Resolved", "IgnoredThisRun", "Fixed" }; // GAP-10 per-run, GAP-18 unified
    public static readonly string[] IssueSortFields = { "ruleCode", "severity", "affectedPages", "category", "status" };
    public static readonly string[] LinkSortFields = { "sourceUrl", "targetUrl", "anchor", "status", "hops" };
    public static readonly string[] ImageSortFields = { "pageUrl", "imageUrl", "size", "status" };
    public static readonly string[] SortDirections = { "asc", "ascending", "desc", "descending" };

    public static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase) || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsEmptyOrOneOf(string? value, string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    /// <summary>LINK-001 or IMG-001 style codes (any three-digit code; unknown codes simply match nothing).</summary>
    public static bool IsRuleCode(string? value) =>
        string.IsNullOrWhiteSpace(value) || Regex.IsMatch(value, @"^(?i)(LINK|IMG)-\d{3}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>All, NotChecked, a status class (2xx..5xx) or an exact HTTP status code.</summary>
    public static bool IsLinkStatus(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase) || value.Equals("NotChecked", StringComparison.OrdinalIgnoreCase)
        || Regex.IsMatch(value.Trim(), @"^([1-5]xx|[1-5]\d\d)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static bool IsDescending(string? sortDirection) => (sortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase);
}
