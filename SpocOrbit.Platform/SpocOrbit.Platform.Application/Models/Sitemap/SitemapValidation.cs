using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Models.Sitemap;

/// <summary>BE-ON-008: allow-lists and helpers shared by the request validators (shape checks only; unknown values never reach the SQL text).</summary>
public static class SitemapValidation
{
    public static readonly string[] Severities = { "Error", "Warning", "Info" };
    public static readonly string[] FileTypes = { "Sitemap", "SitemapIndex" };
    public static readonly string[] ValidationStatuses = { "Valid", "Warning", "Invalid", "Failed" };
    public static readonly string[] DiscoverySources = { "RobotsTxt", "CommonLocation", "SitemapIndex", "Manual" };
    public static readonly string[] Indexabilities = { "Indexable", "Noindex", "Unknown" };
    public static readonly string[] CanonicalStatuses = { "Match", "Conflict", "Unavailable" };
    public static readonly string[] SitemapSortFields = { "url", "type", "urlCount", "status", "lastModified", "size" };
    public static readonly string[] UrlSortFields = { "url", "status", "crawlStatus", "issues", "lastCrawled" };
    public static readonly string[] IssueSortFields = { "ruleCode", "severity", "affectedUrls" };
    public static readonly string[] SortDirections = { "asc", "ascending", "desc", "descending" };

    public static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase) || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsEmptyOrOneOf(string? value, string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    /// <summary>SM-001 style codes (any three-digit code; unknown codes simply match nothing).</summary>
    public static bool IsRuleCode(string? value) =>
        string.IsNullOrWhiteSpace(value) || Regex.IsMatch(value, @"^(?i)SM-\d{3}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static bool IsDescending(string? sortDirection) => (sortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase);
}
