namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>Resource limits for the safe HTTP crawler (bound from the "Crawler" config section).</summary>
public sealed class CrawlerOptions
{
    public const string SectionName = "Crawler";

    public int MaxPages { get; set; } = 50;
    public int MaxDepth { get; set; } = 2;
    public int Concurrency { get; set; } = 4;
    public int PageTimeoutSeconds { get; set; } = 10;
    public int MaxResponseBytes { get; set; } = 1_048_576; // 1 MB
    public int MaxRedirects { get; set; } = 3;
    /// <summary>When true, links on sub-domains of the site host are followed too.</summary>
    public bool AllowSubdomains { get; set; } = true;

    // ---- Crawl orchestration (DG-ON-002) ----
    // Server-side ceilings: no configuration or request can exceed these (they sit inside the DB CHECK ranges).
    public int ServerMaxPages { get; set; } = 5000;
    public int ServerMaxDepth { get; set; } = 10;
    public int ServerMaxTimeLimitSeconds { get; set; } = 3600;
    public long ServerMaxPageSizeBytes { get; set; } = 10 * 1024 * 1024;
    public int ServerMaxConcurrency { get; set; } = 10;
    public decimal ServerMaxRequestsPerHostSecond { get; set; } = 10m;
    public int MaxSeedUrls { get; set; } = 100;
    public int MaxAllowedDomains { get; set; } = 20;
    /// <summary>Defaults applied when a website has no saved configuration (conservative; not the server ceilings).</summary>
    public int DefaultTimeLimitSeconds { get; set; } = 900;
    public decimal DefaultRequestsPerHostSecond { get; set; } = 5m;
    /// <summary>Version of the SEO rule set a crawl is audited with; stamped on every crawl job and snapshot.
    /// GAP-05: 1.1.0 = one owner per SEO check (duplicate rules re-coded / disabled, see <c>SeoRuleOwnership</c>).
    /// GAP-08: 1.2.0 = HTTPS / mixed content re-coded to TECH-012 / TECH-013.</summary>
    public string RuleSetVersion { get; set; } = "1.2.0";
    /// <summary>Transient fetch failures (timeout, network, 429/5xx) are retried this many times with exponential backoff.</summary>
    public int MaxRetries { get; set; } = 2;
    public int RetryBackoffMilliseconds { get; set; } = 500;
    /// <summary>DG-ON-017: ceiling for a website's own retry count (crawl settings); the delay stays <see cref="RetryBackoffMilliseconds"/>.</summary>
    public int ServerMaxRetries { get; set; } = 3;
    /// <summary>DG-ON-017: include/exclude URL patterns per website (each at most 200 characters).</summary>
    public int MaxUrlPatterns { get; set; } = 20;
    /// <summary>Sitemap/robots discovery bounds (protect against sitemap bombs and nested indexes).</summary>
    public int MaxSitemapFiles { get; set; } = 20;
    public int MaxSitemapBytes { get; set; } = 5 * 1024 * 1024;
    public int MaxRobotsBytes { get; set; } = 512 * 1024;
    /// <summary>A Running job whose heartbeat is older than this is treated as orphaned and re-queued.</summary>
    public int StaleJobMinutes { get; set; } = 10;
    /// <summary>
    /// GAP-15: how long a claimed job stays leased to its runner without a heartbeat. Every progress write renews it; a Running job
    /// is reclaimed only after it expires. Clamped to at least 60 seconds.
    /// </summary>
    public int LeaseSeconds { get; set; } = 600;
    /// <summary>GAP-15: pace requests per host through the shared database slots (all runner processes) instead of in-process only.</summary>
    public bool SharedHostRateLimit { get; set; } = true;
    public string UserAgent { get; set; } = "SpocOrbitBot";
    /// <summary>How often a running job re-reads its persisted status to notice a user cancellation.</summary>
    public int CancelPollMilliseconds { get; set; } = 1000;

    // ---- JavaScript rendering (DG-CRAWL-004) ----
    /// <summary>Whether the Playwright renderer is available on this host (needs a browser-capable container).</summary>
    public bool RenderEnabled { get; set; } = false;
    public int RenderTimeoutSeconds { get; set; } = 20;
    /// <summary>Max concurrent browser pages (bounds memory).</summary>
    public int RenderConcurrency { get; set; } = 2;
    /// <summary>Playwright wait condition: "load", "domcontentloaded", or "networkidle".</summary>
    public string RenderWaitUntil { get; set; } = "networkidle";
}
