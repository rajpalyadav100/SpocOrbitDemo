namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>BE-ON-008 tunables, bound from the "Analysis:Sitemap" section (every default works without any setting). Plain singleton, same pattern as
/// <see cref="LinksImagesOptions"/>. Secrets never belong here. Rule severities are overridable per rule code; definitions are versioned in the code catalog.</summary>
public sealed class SitemapAuditOptions
{
    public const string SectionName = "Analysis:Sitemap";

    /// <summary>Gate for the background worker (the API still accepts and queues runs when it is off).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>A claimed run older than this is considered abandoned (worker crash) and is claimed again. Progress updates renew the lease.</summary>
    public int LeaseSeconds { get; set; } = 600;

    // ---- security and size bounds ----
    /// <summary>Maximum downloaded size of one sitemap file; larger files are rejected (never parsed).</summary>
    public int MaxSitemapBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>Design gap 7: characters of each downloaded sitemap kept for the Source XML view and download (0 = keep none). Longer files are cut.</summary>
    public int MaxStoredSourceChars { get; set; } = 1_000_000;

    /// <summary>Maximum URL (or child sitemap) entries read from one file; the rest is ignored and reported as a warning.</summary>
    public int MaxUrlsPerSitemap { get; set; } = 50_000;

    /// <summary>Maximum URL entries kept for one run across all files.</summary>
    public int MaxTotalUrls { get; set; } = 200_000;

    /// <summary>Maximum nesting of sitemap indexes (0 = only top-level files). Cycles are prevented separately by a visited set.</summary>
    public int MaxDepth { get; set; } = 3;

    /// <summary>Maximum sitemap files fetched in one run.</summary>
    public int MaxSitemapFiles { get; set; } = 50;

    public int RequestTimeoutSeconds { get; set; } = 15;

    /// <summary>Transient failures (timeout, network, 408/429/5xx) are retried this many times with exponential backoff.</summary>
    public int MaxRetries { get; set; } = 2;

    public int RetryBackoffMilliseconds { get; set; } = 500;

    /// <summary>Sitemap files fetched at the same time (bounded concurrency).</summary>
    public int MaxConcurrency { get; set; } = 3;

    /// <summary>Minimum gap between two sitemap requests of one run (crawl rate limit).</summary>
    public int MinRequestIntervalMilliseconds { get; set; } = 200;

    /// <summary>Response content types accepted for a sitemap; others are reported as a warning on the file.</summary>
    public string[] AllowedContentTypes { get; set; } = { "application/xml", "text/xml", "application/x-xml", "application/atom+xml", "application/rss+xml" };

    /// <summary>Well-known locations probed when robots.txt declares no sitemap.</summary>
    public string[] CommonLocations { get; set; } = { "/sitemap.xml", "/sitemap_index.xml" };

    /// <summary>When true, sitemap files and URLs on sub-domains of the website host (and of allowed domains) are in scope.</summary>
    public bool AllowSubdomains { get; set; } = true;

    // ---- comparison and output bounds ----
    public int MaxCrawlPages { get; set; } = 50_000;

    /// <summary>Affected URLs kept per rule in the stored snapshot (the real total is always kept).</summary>
    public int MaxAffectedPerRule { get; set; } = 2_000;

    /// <summary>Affected URLs returned by the issue detail endpoint.</summary>
    public int DetailAffectedLimit { get; set; } = 50;

    /// <summary>Severity per rule code ("Error", "Warning" or "Info"), for example <c>SM-007 = Warning</c>. Unknown codes and values are ignored.</summary>
    public Dictionary<string, string> SeverityOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
