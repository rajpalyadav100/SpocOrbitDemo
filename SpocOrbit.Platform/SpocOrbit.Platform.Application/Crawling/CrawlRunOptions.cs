using System.Text.Json;
using SpocOrbit.Platform.Application.Configuration;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>
/// DG-ON-002: immutable snapshot of the effective limits, discovery sources and seed URLs a crawl job was created with.
/// Stored as crawl_jobs.options_json so a run is reproducible and unaffected by later configuration or plan changes.
/// </summary>
public sealed record CrawlRunOptions(
    int MaxPages,
    int MaxDepth,
    int TimeLimitSeconds,
    long MaxPageSizeBytes,
    int MaxConcurrency,
    double RequestsPerHostSecond,
    bool DiscoverHomepage,
    bool DiscoverSitemap,
    bool DiscoverSeedUrls,
    IReadOnlyList<string> SeedUrls,
    IReadOnlyList<string> AllowedDomains,
    bool RespectRobotsTxt,
    bool FollowRedirects,
    // DG-ON-017 (additive; null/absent on older snapshots keeps the previous behaviour)
    string? SourceMode = null,
    string? SitemapUrl = null,
    IReadOnlyList<string>? IncludePatterns = null,
    IReadOnlyList<string>? ExcludePatterns = null,
    int? MaxRetries = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Returns null for empty or malformed JSON (callers fall back to <see cref="Legacy"/>).</summary>
    public static CrawlRunOptions? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<CrawlRunOptions>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Options for a job that has no snapshot (queued before this feature shipped): homepage-only discovery within the
    /// global <see cref="CrawlerOptions"/> limits, i.e. the pre-existing behaviour, with robots.txt respected.
    /// </summary>
    public static CrawlRunOptions Legacy(CrawlerOptions o) => new(
        o.MaxPages, o.MaxDepth, o.DefaultTimeLimitSeconds, o.MaxResponseBytes, Math.Max(1, o.Concurrency),
        (double)o.DefaultRequestsPerHostSecond,
        DiscoverHomepage: true, DiscoverSitemap: false, DiscoverSeedUrls: false,
        SeedUrls: Array.Empty<string>(), AllowedDomains: Array.Empty<string>(),
        RespectRobotsTxt: true, FollowRedirects: true);

    /// <summary>Short human summary persisted as crawl_jobs.crawl_source_summary (max 500 chars).</summary>
    public string SourceSummary()
    {
        var parts = new List<string>();
        if (DiscoverHomepage) parts.Add("Homepage");
        if (DiscoverSitemap) parts.Add("Sitemap");
        if (DiscoverSeedUrls && SeedUrls.Count > 0) parts.Add($"Seed URLs ({SeedUrls.Count})");
        if (SourceMode == CrawlSourceModes.ExistingUrls) parts.Add("Previously discovered URLs");
        return parts.Count == 0 ? "None" : string.Join(", ", parts);
    }
}
