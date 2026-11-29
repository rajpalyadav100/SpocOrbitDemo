using SpocOrbit.Platform.Application.Seo.Sitemap;

namespace SpocOrbit.Platform.Application.Models.Sitemap;

// BE-ON-008 contracts. Camel-case JSON, string enums (as everywhere else); the web client copies these by hand later (FE-ON-008).

// ---- API DTOs ----

/// <summary>Result of the validate (queue) call. <see cref="AlreadyInProgress"/> is true when a run was already queued or running for the audit.</summary>
public sealed record SitemapRunResultDto(Guid AuditId, Guid RunId, string Status, string Message, bool AlreadyInProgress);

/// <summary>Dashboard totals of one audit. Comparison values are null (not zero) while <see cref="ComparisonState"/> is Unavailable or NotEvaluated.</summary>
public sealed record SitemapSummaryDto(Guid WebsiteId, Guid AuditId, string ProcessingStatus, DateTimeOffset? LastProcessedAt, string? RuleSetVersion,
    int SitemapCount, int SitemapIndexCount, int SitemapFileCount, int TotalSitemapUrls, int ValidUrls, int WarningUrls, int ErrorUrls,
    int? MatchedCrawlCount, int? SitemapOnlyCount, int? CrawlOnlyCount, string ComparisonState, int IssueCount, IReadOnlyList<string> FailedRules);

/// <summary>One discovered sitemap file (list row).</summary>
public sealed record SitemapDto(Guid Id, string SitemapUrl, string SitemapType, Guid? ParentSitemapId, string? ParentSitemapUrl, int UrlCount, string ValidationStatus,
    DateTimeOffset? LastModified, long? FileSizeBytes, string? DiscoverySource);

/// <summary>Sitemap detail: the list row plus download and processing evidence and counts.</summary>
public sealed record SitemapDetailDto(Guid Id, Guid WebsiteId, Guid AuditId, string SitemapUrl, string SitemapType, Guid? ParentSitemapId, string? ParentSitemapUrl,
    string ValidationStatus, string ProcessingStatus, int? HttpStatusCode, string? ContentType, long? FileSizeBytes, DateTimeOffset? LastModified, string? DiscoverySource,
    DateTimeOffset? DiscoveredAt, DateTimeOffset? ProcessedAt, int TotalUrls, int ValidUrls, int WarningCount, int ErrorCount, string? ErrorMessage);

/// <summary>One URL of a sitemap (list row).</summary>
public sealed record SitemapUrlDto(Guid Id, Guid SitemapId, string Url, string? NormalizedUrl, string ValidationStatus, string IndexabilityStatus, string? CanonicalUrl,
    string? CanonicalMatchStatus, int? CrawlStatusCode, bool? IsFoundInCrawl, DateTimeOffset? LastCrawledAt, int IssueCount, string? ValidationMessage,
    DateTimeOffset? LastModified, string? ChangeFrequency, decimal? Priority);

/// <summary>One issue = one rule of the audit's snapshot. GAP-24: <see cref="Status"/> is the rule's GAP-18 unified status (or this audit's IgnoredThisRun
/// overlay), Resolved when no URL is affected.</summary>
public sealed record SitemapIssueDto(Guid Id, string RuleCode, string RuleName, string Severity, string RuleVersion, int AffectedUrls, string? SampleEvidence,
    string Recommendation, DateTimeOffset? FirstDetectedAt, DateTimeOffset? LastDetectedAt, string Status);

public sealed record SitemapAffectedDto(string Url, string? NormalizedUrl, string SitemapUrl, Guid? SitemapId, string Evidence);

/// <summary>Issue detail. <see cref="Evidence"/> is the XML error message or the URL comparison evidence of the first affected URL.</summary>
public sealed record SitemapIssueDetailDto(SitemapIssueDto Issue, Guid AuditId, string Description, string? SitemapUrl, string? Evidence, string Recommendation,
    int TotalAffected, IReadOnlyList<SitemapAffectedDto> AffectedUrls, DateTimeOffset? AuditedAt);

/// <summary>Sitemap versus crawl comparison. When <see cref="State"/> is Unavailable the crawl-based counts are null: there is no crawl data to compare with.</summary>
public sealed record SitemapComparisonDto(Guid WebsiteId, Guid AuditId, string State, DateTimeOffset? ProcessedAt, int TotalSitemapUrls, int ValidUrls, int WarningUrls,
    int ErrorUrls, int? MatchedWithCrawl, int? SitemapOnly, int? CrawlOnly, int? CanonicalConflicts, int? NoindexUrls);

// ---- filters ----

public sealed record SitemapListFilter(string? Search, string? Type, string? Status, string? Discovery, string? SortBy, bool Descending);

public sealed record SitemapUrlFilter(string? Search, string? Status, string? Indexability, string? CanonicalStatus, bool? FoundInCrawl, string? SortBy, bool Descending);

public sealed record SitemapIssueFilter(string? Search, string? Severity, string? RuleCode, string? SortBy, bool Descending);

// ---- GAP-06: CSV export ----

/// <summary>GAP-06: a streamed CSV. The writer runs after the response starts, so ownership is proven before this is returned.</summary>
public sealed record SitemapExportDto(string FileName, Func<Stream, CancellationToken, Task> WriteAsync);

/// <summary>GAP-06: exportable datasets. <see cref="Urls"/> is one sitemap file's URLs (as in the grid), so it needs a sitemap id.</summary>
public static class SitemapExportScopes
{
    public const string Issues = "issues";
    public const string Urls = "urls";

    public static readonly IReadOnlyList<string> All = new[] { Issues, Urls };
}

// ---- persistence rows (Dapper) ----

/// <summary>A queued/running/completed sitemap run (also the immutable snapshot of that run in <see cref="ResultsJson"/>).</summary>
public sealed class SitemapRunRow
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public string RuleSetVersion { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Phase { get; set; }
    public int IssueCount { get; set; }
    public string? ResultsJson { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class SitemapWorkItem
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
}

/// <summary>
/// Design gap 7: the stored source of one sitemap file. <see cref="Available"/> is false when nothing was stored (the download failed, or the
/// audit ran before sources were kept); <see cref="Truncated"/> says the stored text is cut at the configured limit.
/// </summary>
public sealed record SitemapSourceDto(Guid SitemapId, string SitemapUrl, bool Available, string? Content, bool Truncated, int? StoredChars, long? FileSizeBytes,
    string? ContentType, string? UnavailableReason);

/// <summary>Design gap 7: Dapper row of dbo.seo_sitemap_sources.</summary>
public sealed class SitemapSourceRow
{
    public string Content { get; set; } = string.Empty;
    public int StoredChars { get; set; }
    public bool Truncated { get; set; }
}

public sealed class SitemapAuditRow
{
    public Guid Id { get; set; }
    public string SitemapUrl { get; set; } = string.Empty;
    public string SitemapType { get; set; } = string.Empty;
    public Guid? ParentSitemapId { get; set; }
    public string? ParentSitemapUrl { get; set; }
    public int TotalUrls { get; set; }
    public int ValidUrls { get; set; }
    public int WarningCount { get; set; }
    public int ErrorCount { get; set; }
    public string? ValidationStatus { get; set; }
    public string ProcessingStatus { get; set; } = string.Empty;
    public int? HttpStatusCode { get; set; }
    public string? ContentType { get; set; }
    public long? FileSizeBytes { get; set; }
    public DateTimeOffset? LastModified { get; set; }
    public string? DiscoverySource { get; set; }
    public DateTimeOffset? DiscoveredAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed class SitemapUrlRow
{
    public Guid Id { get; set; }
    public Guid SitemapId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? NormalizedUrl { get; set; }
    public string ValidationStatus { get; set; } = string.Empty;
    public string IndexabilityStatus { get; set; } = string.Empty;
    public string? CanonicalUrl { get; set; }
    public string? CanonicalMatchStatus { get; set; }
    public int? CrawlStatusCode { get; set; }
    public bool? IsFoundInCrawl { get; set; }
    public DateTimeOffset? LastCrawledAt { get; set; }
    public int IssueCount { get; set; }
    public string? ValidationMessage { get; set; }
    public DateTimeOffset? LastModified { get; set; }
    public string? ChangeFrequency { get; set; }
    public decimal? Priority { get; set; }
}

/// <summary>Counts of the persisted rows of one audit (the summary reads these so its numbers always match the listings).</summary>
public sealed class SitemapTotalsRow
{
    public int SitemapCount { get; set; }
    public int IndexCount { get; set; }
    public int FileCount { get; set; }
    public int TotalUrls { get; set; }
    public int ValidUrls { get; set; }
    public int WarningUrls { get; set; }
    public int ErrorUrls { get; set; }
    public int MatchedUrls { get; set; }
    public int SitemapOnlyUrls { get; set; }
}

public sealed class SitemapFindingDateRow
{
    public string RuleCode { get; set; } = string.Empty;
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
}

// ---- persistence inputs ----

/// <summary>One sitemap file to upsert (unique per crawl job and URL hash).</summary>
public sealed record SitemapAuditSave(Guid? ParentId, string Url, string Type, string AuditStatus, string ValidationStatus, string DiscoverySource,
    DateTimeOffset DiscoveredAt, int? HttpStatus, string? ContentType, long? Bytes, DateTimeOffset? LastModified, int TotalUrls, int ProcessedUrls, int ValidUrls,
    int WarningUrls, int InvalidUrls, int ErrorUrls, string? ErrorCode, string? ErrorMessage, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt);

/// <summary>One sitemap URL to upsert (unique per sitemap and URL hash). Serialized to JSON for the OPENJSON batch; null values are legal.</summary>
public sealed record SitemapUrlSave(string SourceUrl, string Url, string? NormalizedUrl, string UrlHash, string? LastModRaw, DateTimeOffset? LastModifiedAt,
    string? ChangeFrequency, decimal? Priority, string ValidationStatus, int? CrawlStatusCode, bool IsValid, bool? IsIndexable, string? CanonicalUrl, string? CanonicalHash,
    string? CanonicalMatch, bool? IsFoundInCrawl, DateTimeOffset? LastCrawledAt, int IssueCount, string? Message, DateTimeOffset CheckedAt);

// ---- run snapshot (results_json) ----

public sealed record SitemapAffected(string Url, string? NormalizedUrl, string SitemapUrl, Guid? SitemapId, string Evidence);

public sealed record SitemapRuleResult(string RuleCode, string RuleName, string Severity, string RuleVersion, string Description, string Recommendation,
    int AffectedUrls, IReadOnlyList<SitemapAffected> Affected);

public sealed record SitemapResults(SitemapComparisonStats Comparison, IReadOnlyList<SitemapRuleResult> Rules, IReadOnlyList<string> FailedRules);
