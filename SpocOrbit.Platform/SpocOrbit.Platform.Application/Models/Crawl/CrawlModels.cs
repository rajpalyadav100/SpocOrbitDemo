namespace SpocOrbit.Platform.Application.Models.Crawl;

// ---- inputs ----
/// <summary>DG-ON-002: <paramref name="Sources"/> / <paramref name="SeedUrls"/> are optional per-run overrides of the saved configuration.</summary>
public sealed record CreateCrawlJobInput(
    string? IdempotencyKey,
    Guid? ScheduleId = null,
    Guid? ConfigurationId = null,
    CrawlSourcesInput? Sources = null,
    IReadOnlyList<string>? SeedUrls = null);
public sealed record SetScheduleInput(string Frequency);

// ---- outputs ----
public sealed record CrawlJobDto(
    Guid Id,
    Guid WebsiteId,
    string Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int PagesCrawled,
    string? Error,
    // DG-ON-002 (additive and defaulted so existing callers and the frontend contract keep working)
    int PagesDiscovered = 0,
    int PagesQueued = 0,
    int PagesSkipped = 0,
    int PagesFailed = 0,
    DateTimeOffset? CancelledAt = null,
    // DG-CRAWL-XXX (additive; null = not measured, i.e. a job that ran before these metrics existed)
    int? UrlsFound = null,
    int? DuplicateUrls = null,
    int? PagesSkippedByLimit = null,
    int? PageLimit = null,
    bool? LimitReached = null,
    string? StopReason = null);

/// <summary>
/// DG-CRAWL-XXX: per-run metrics persisted next to the DG-ON-002 progress counters. <paramref name="UrlsFound"/> counts valid,
/// in-scope candidates before deduplication; <paramref name="Duplicates"/> those whose identity was already seen in this job;
/// <paramref name="SkippedByLimit"/> unique eligible URLs not fetched because the plan allowance was used up.
/// </summary>
public sealed record CrawlRunMetrics(
    int UrlsFound,
    int Duplicates,
    int SkippedByLimit,
    int? PageLimit,
    bool LimitReached,
    string? StopReason);

public sealed record CrawlScheduleDto(
    string Frequency,
    bool Enabled,
    DateTimeOffset? NextRunAt,
    DateTimeOffset? LastRunAt);

public sealed record CrawlStatusDto(
    Guid WebsiteId,
    CrawlJobDto? LatestJob,
    DateTimeOffset? LastCrawlAt,
    CrawlScheduleDto? Schedule);

// ---- Dapper rows ----
public sealed class CrawlJobRow
{
    public Guid Id { get; set; }
    /// <summary>Design gap 2: the job's 1-based position among its website's jobs requested on the same UTC day (history list only).</summary>
    public int? AuditSequence { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid? ScheduleId { get; set; }
    public int Status { get; set; }
    public string? IdempotencyKey { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int PagesCrawled { get; set; }
    public string? Error { get; set; }

    // ---- DG-ON-002 ----
    public Guid? AuditConfigurationId { get; set; }
    public int PagesDiscovered { get; set; }
    public int PagesQueued { get; set; }
    public int PagesSkipped { get; set; }
    public int PagesFailed { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CrawlSourceSummary { get; set; }
    public string? RuleSetVersion { get; set; }
    public string? OptionsJson { get; set; }

    // ---- DG-CRAWL-XXX (NULL for jobs that ran before the metrics existed) ----
    public int? UrlsFound { get; set; }
    public int? UrlsDuplicate { get; set; }
    public int? PagesSkippedLimit { get; set; }
    public int? PageLimit { get; set; }
    public bool? LimitReached { get; set; }
    public string? StopReason { get; set; }

    /// <summary>
    /// GAP-15: the lease token stamped by the claim that handed this job to a runner (only set by the claim). Every runner write
    /// is guarded by it, so a runner whose lease was reclaimed can no longer change the job.
    /// </summary>
    public Guid? LeaseOwner { get; set; }

    /// <summary>Findings linked to this job; only populated by the detail/history queries.</summary>
    public int IssuesFound { get; set; }
}

public sealed class CrawlScheduleRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid OrganizationId { get; set; }
    public int Frequency { get; set; }
    public bool Enabled { get; set; }
    public DateTimeOffset? NextRunAt { get; set; }
    public DateTimeOffset? LastRunAt { get; set; }

    // ---- DG-ON-013 F2 (additive; defaults keep legacy rows and hand-built rows working) ----
    public string Timezone { get; set; } = "UTC";
    public int? DayOfWeek { get; set; }
    /// <summary>GAP-30: 1-28 for Monthly schedules, otherwise null.</summary>
    public int? DayOfMonth { get; set; }
    public TimeSpan? TimeOfDay { get; set; }
    public string PageScope { get; set; } = "All";
    public string? SelectedPagesJson { get; set; }
    public int ConsecutiveFailures { get; set; }
}

// ---- crawler transport result (DG-CRAWL-003) ----
/// <summary><paramref name="Headers"/> (BE-FIX-002) carries only the cache-related response headers (Age, cf-cache-status, x-cache); it is
/// null for rendered pages. DG-ON-002 adds the redirect chain, response size and a failure classification. GAP-29: <paramref name="BodyPrefix"/> holds the
/// leading bytes of an image response when <see cref="Ports.Out.PageFetchLimits.ImagePrefixBytes"/> asked for them (null otherwise).</summary>
public sealed record FetchedPage(string FinalUrl, int? StatusCode, string? Html, string? Error,
    IReadOnlyDictionary<string, string>? Headers = null, string? ContentType = null,
    IReadOnlyList<string>? RedirectChain = null, long? ResponseBytes = null,
    FetchErrorKind ErrorKind = FetchErrorKind.None, bool Truncated = false, byte[]? BodyPrefix = null)
{
    public bool IsHtml => Html is not null;
}

/// <summary>DG-ON-002: why a fetch produced no response. Drives retry (Timeout/Network only) and the Skipped-vs-Failed split (Blocked).</summary>
public enum FetchErrorKind
{
    None = 0,
    Timeout = 1,
    Network = 2,
    /// <summary>Rejected by the SSRF/network policy; never retried and never counted as a fetch failure.</summary>
    Blocked = 3,
    Invalid = 4,
    TooManyRedirects = 5
}

/// <summary>DG-ON-002: result of fetching a small text resource (robots.txt, sitemap XML) through the same SSRF-guarded path.</summary>
public sealed record FetchedText(string FinalUrl, int? StatusCode, string? Text, string? Error,
    FetchErrorKind ErrorKind = FetchErrorKind.None, string? ContentType = null, long? ResponseBytes = null);

// ---- JavaScript rendering (DG-CRAWL-004) ----
/// <summary>Result of rendering a page in a headless browser.
/// GAP-11: <paramref name="FinalUrl"/> is the page URL after navigation (server and client-side redirects) and <paramref name="RedirectChain"/>
/// the redirect targets in order (as the HTTP fetcher records them); both are null when the renderer does not report them.</summary>
public sealed record RenderedResult(int? StatusCode, string Html, string? FinalUrl = null, IReadOnlyList<string>? RedirectChain = null);

// ---- DG-ON-002: crawl configuration ----
public sealed record CrawlLimitsDto(
    int MaxPages, int MaxDepth, int TimeLimitSeconds, long MaxPageSizeBytes, int MaxConcurrency, decimal RequestsPerHostSecond);

public sealed record CrawlSourcesDto(bool Homepage, bool Sitemap, bool SeedUrls);

public sealed record CrawlPolicyDto(bool RespectRobotsTxt, bool BlockPrivateNetworks, bool PreventSsrf, bool FollowRedirects);

/// <summary><paramref name="ConfigurationId"/> is null when the website has no saved configuration (server defaults are returned).</summary>
public sealed record CrawlConfigurationDto(
    Guid WebsiteId,
    Guid? ConfigurationId,
    string Name,
    CrawlLimitsDto Limits,
    CrawlSourcesDto Sources,
    IReadOnlyList<string> SeedUrls,
    IReadOnlyList<string> AllowedDomains,
    CrawlPolicyDto Policy,
    string RuleSetVersion,
    CrawlLimitsDto ServerMaximums,
    // DG-ON-XXX: On-Page analyses run automatically after every completed crawl (PostCrawlModules codes, run order).
    IReadOnlyList<string>? PostCrawlAnalyses = null);

public sealed record CrawlLimitsInput(
    int? MaxPages, int? MaxDepth, int? TimeLimitSeconds, long? MaxPageSizeBytes, int? MaxConcurrency, decimal? RequestsPerHostSecond);

public sealed record CrawlSourcesInput(bool? Homepage, bool? Sitemap, bool? SeedUrls);

public sealed record CrawlPolicyInput(bool? RespectRobotsTxt, bool? FollowRedirects);

public sealed record SaveCrawlConfigurationInput(
    string? Name,
    CrawlLimitsInput? Limits,
    CrawlSourcesInput? Sources,
    IReadOnlyList<string>? SeedUrls,
    IReadOnlyList<string>? AllowedDomains,
    CrawlPolicyInput? Policy,
    // DG-ON-XXX: null keeps the saved selection; an empty list turns every automatic analysis off.
    IReadOnlyList<string>? PostCrawlAnalyses = null);

public sealed class CrawlConfigurationRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MaxPages { get; set; }
    public int MaxDepth { get; set; }
    public int TimeLimitSeconds { get; set; }
    public long MaxPageSizeBytes { get; set; }
    public int MaxConcurrency { get; set; }
    public decimal RequestsPerHostSecond { get; set; }
    public bool DiscoverHomepage { get; set; }
    public bool DiscoverSitemap { get; set; }
    public bool DiscoverSeedUrls { get; set; }
    public string? SeedUrlsJson { get; set; }
    public string? AllowedDomainsJson { get; set; }
    public bool RespectRobotsTxt { get; set; }
    public bool FollowRedirects { get; set; }
    public string? RuleSetVersion { get; set; }
    /// <summary>DG-ON-XXX: JSON array of PostCrawlModules codes; null = never chosen (defaults apply).</summary>
    public string? PostCrawlModulesJson { get; set; }
    // ---- DG-ON-017: crawl settings (V086; null/defaults on rows saved before) ----
    public string? CrawlSourceMode { get; set; }
    public string? SitemapUrl { get; set; }
    public string? IncludePatternsJson { get; set; }
    public string? ExcludePatternsJson { get; set; }
    public bool SkipUnchangedPages { get; set; }
    public bool RetryFailedPages { get; set; } = true;
    public int? MaxPageRetries { get; set; }
    public Guid? UpdatedBy { get; set; }
}

// ---- DG-ON-002: job detail and history ----
/// <summary>
/// Job counters. <c>Discovered</c> = unique eligible URLs. DG-CRAWL-XXX adds <c>Found</c> (before dedupe), <c>Duplicates</c> and
/// <c>SkippedByLimit</c>; they are null for jobs that ran before these metrics existed.
/// </summary>
public sealed record CrawlCountsDto(int Discovered, int Queued, int Crawled, int Skipped, int Failed,
    int? Found = null, int? Duplicates = null, int? SkippedByLimit = null);

public sealed record CrawlJobDetailDto(
    Guid JobId,
    Guid WebsiteId,
    string Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    int ProgressPercent,
    CrawlCountsDto Counts,
    long ElapsedSeconds,
    int IssuesFound,
    string? RuleSetVersion,
    string? CrawlSourceSummary,
    string? Error,
    // DG-CRAWL-XXX (additive)
    int? PageLimit = null,
    bool? LimitReached = null,
    string? StopReason = null);

public sealed record CrawlHistoryItemDto(
    Guid JobId,
    DateTimeOffset RequestedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int PagesDiscovered,
    int PagesCrawled,
    int IssuesFound,
    string Status,
    // DG-CRAWL-XXX (additive)
    int? PagesSkippedByLimit = null,
    bool? LimitReached = null,
    // Design gap 2 (additive): readable audit number, for example "AUD-20261112-001".
    string? AuditCode = null);

/// <summary>Design gap 2: the readable audit number shown in the UI ("AUD-20261112-001").</summary>
public static class AuditCodes
{
    /// <summary>"AUD-" + the UTC request date + the job's 1-based position among its website's jobs of that day (3 digits or more).</summary>
    public static string? Format(DateTimeOffset requestedAt, int? sequence) =>
        sequence is > 0 ? $"AUD-{requestedAt.UtcDateTime:yyyyMMdd}-{sequence.Value:000}" : null;
}
