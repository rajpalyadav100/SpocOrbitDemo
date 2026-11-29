using System.Text.Json;

namespace SpocOrbit.Platform.Application.Models.AuditHistory;

// DG-ON-013 Flow 1: audit snapshots, history, comparison and issue lifecycle.

/// <summary>Allow-lists shared by the validators and the repository (unknown values never reach SQL).</summary>
public static class AuditHistoryRules
{
    public const string Available = "Available";
    public const string Partial = "Partial";
    public const string Unavailable = "Unavailable";

    public static readonly string[] SnapshotTypes = { "Audit", "Manual", "Scheduled", "Reaudit" };
    public static readonly string[] AuditStatuses = { "Queued", "Running", "Completed", "Failed", "Cancelled" };
    public static readonly string[] SnapshotSortFields = { "created", "completed", "status", "type", "totalIssues", "pages", "score" };
    public static readonly string[] Severities = { "Critical", "High", "Medium", "Low" };
    public static readonly string[] Classifications = { "New", "Persistent", "Resolved", "Regressed" };
    /// <summary>Design gap 6: Issue Lifecycle sort fields (default lastDetected, newest first).</summary>
    public static readonly string[] LifecycleSortFields = { "lastDetected", "firstDetected", "ruleCode", "classification", "severity" };
    /// <summary>Design gap 6: Issue Lifecycle category filter values (the persisted finding categories).</summary>
    public static readonly string[] Categories = Enum.GetNames<SpocOrbit.Platform.Domain.Enum.SeoCategory>();
    /// <summary>Design gap 6: most rows one CSV export writes; the rest is left out and the file says so in its last line.</summary>
    public const int MaxExportRows = 50_000;
    /// <summary>GAP-18: the unified issue status set (plus the legacy None, read as Open) accepted as a lifecycle filter.</summary>
    public static readonly string[] ReviewStatuses = IssueStatuses.Filterable;

    /// <summary>Maps the persisted finding severity (Info=0, Warning=1, Error=2) onto the story's four levels. Critical is not produced yet.</summary>
    public static string SeverityLabel(int severity) => severity switch { >= 2 => "High", 1 => "Medium", _ => "Low" };
}

// ---- Dapper rows ----

public sealed class SnapshotRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string? SnapshotName { get; set; }
    public string SnapshotType { get; set; } = "Audit";
    public string AuditStatus { get; set; } = "Completed";
    public int TotalPages { get; set; }
    public int PagesCrawled { get; set; }
    public int TotalIssues { get; set; }
    public int CriticalIssues { get; set; }
    public int HighIssues { get; set; }
    public int MediumIssues { get; set; }
    public int LowIssues { get; set; }
    public decimal? OverallScore { get; set; }
    public decimal? TechnicalScore { get; set; }
    public decimal? ContentScore { get; set; }
    public decimal? AccessibilityScore { get; set; }
    public decimal? PerformanceScore { get; set; }
    public string? SummaryJson { get; set; }
    public string? MetricsJson { get; set; }
    public string? CategorySummaryJson { get; set; }
    public string? RuleSetVersion { get; set; }
    public DateTimeOffset? AuditStartedAt { get; set; }
    public DateTimeOffset? AuditCompletedAt { get; set; }
    public DateTimeOffset SnapshotCreatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    /// <summary>Lifecycle transitions recorded by this audit (list query only).</summary>
    public int NewIssues { get; set; }
    public int ResolvedIssues { get; set; }
    public int RegressedIssues { get; set; }
}

/// <summary>Everything needed to persist one snapshot and its issue copy atomically.</summary>
public sealed record NewSnapshot(
    Guid OrganizationId, Guid WebsiteId, Guid CrawlJobId, string Name, string SnapshotType, string RuleSetVersion,
    int TotalPages, int PagesCrawled, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, DateTimeOffset CreatedAt,
    string MetricsJson);

public sealed class SnapshotIssueRow
{
    public Guid FindingId { get; set; }
    public string Fingerprint { get; set; } = "";
    public string RuleCode { get; set; } = "";
    public string? RuleVersion { get; set; }
    public string? Category { get; set; }
    public int Severity { get; set; }
    public string? PageUrl { get; set; }
    public string? Description { get; set; }
}

public sealed class SnapshotPageRow
{
    public string Url { get; set; } = "";
    public int Status { get; set; }
    public int? StatusCode { get; set; }
    public string? Title { get; set; }
    public string? ContentHash { get; set; }
    public int Depth { get; set; }
    public DateTimeOffset? FetchedAt { get; set; }
    public string? FinalUrl { get; set; }
    public string? SkippedReason { get; set; }
}

public sealed class SnapshotRecommendationRow
{
    public Guid Id { get; set; }
    public string RuleCode { get; set; } = "";
    public string? FixType { get; set; }
    public string? ConfidenceBand { get; set; }
    public int Status { get; set; }
    public DateTimeOffset GeneratedAt { get; set; }
}

public sealed class LifecycleStateRow
{
    public Guid WebsiteId { get; set; }
    public string Fingerprint { get; set; } = "";
    public Guid FindingId { get; set; }
    public string RuleCode { get; set; } = "";
    public string? PageUrl { get; set; }
    public string Classification { get; set; } = "New";
    public string ReviewStatus { get; set; } = IssueStatuses.Open;
    public DateTimeOffset FirstDetectedAt { get; set; }
    public DateTimeOffset LastDetectedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? ReappearedAt { get; set; }
    public Guid? LastCrawlJobId { get; set; }
    /// <summary>Design gap 6: the current finding's severity (0..2) and category (<c>SeoCategory</c>); set by the lifecycle list only.</summary>
    public int? Severity { get; set; }
    public int? Category { get; set; }

    public LifecycleStateRow Copy() => (LifecycleStateRow)MemberwiseClone();
}

public sealed class LifecycleEventRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public string Fingerprint { get; set; } = "";
    public Guid FindingId { get; set; }
    public string RuleCode { get; set; } = "";
    public string? PageUrl { get; set; }
    public string? PreviousClassification { get; set; }
    public string NewClassification { get; set; } = "";
    public string? PreviousReviewStatus { get; set; }
    public string NewReviewStatus { get; set; } = "None";
    public DateTimeOffset FirstDetectedAt { get; set; }
    public DateTimeOffset LastDetectedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? ReappearedAt { get; set; }
    public Guid? CrawlJobId { get; set; }
    public Guid? ChangedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>One lifecycle change produced by the engine (or a review-status change); persisted as a state upsert plus an event.</summary>
public sealed record LifecycleTransition(LifecycleStateRow State, string? PreviousClassification, string? PreviousReviewStatus, Guid? CrawlJobId, Guid? ChangedBy);

/// <summary>A finding present in the audit being snapshotted.</summary>
/// <remarks>GAP-18: <paramref name="FindingStatus"/> is the persisted <c>seo_findings.status</c>, used to seed a new issue's status (2 = Ignored).</remarks>
public sealed record LifecyclePresentIssue(string Fingerprint, Guid FindingId, string RuleCode, string? PageUrl, int FindingStatus = 0);

public sealed class ComparisonRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid FromSnapshotId { get; set; }
    public Guid ToSnapshotId { get; set; }
    public bool RuleSetVersionsDiffer { get; set; }
    public int NewCount { get; set; }
    public int ResolvedCount { get; set; }
    public int PersistentCount { get; set; }
    public int RegressedCount { get; set; }
    public decimal? ScoreDelta { get; set; }
    public string ResultJson { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class AuditRunStatsRow
{
    public int Total { get; set; }
    public int Completed { get; set; }
    public int Failed { get; set; }
    public int Cancelled { get; set; }
}

public sealed class LifecycleCountsRow
{
    public int NewIssues { get; set; }
    public int ResolvedIssues { get; set; }
    public int RegressedIssues { get; set; }
}

public sealed class TrendRow
{
    public Guid SnapshotId { get; set; }
    public DateTimeOffset SnapshotCreatedAt { get; set; }
    public int TotalIssues { get; set; }
    public decimal? OverallScore { get; set; }
    public int NewIssues { get; set; }
    public int ResolvedIssues { get; set; }
    public int RegressedIssues { get; set; }
}

public sealed class DistributionRow
{
    public string Key { get; set; } = "";
    public int Count { get; set; }
}

// ---- filters ----

public sealed record AuditHistoryFilter(int Page, int PageSize, string? Search, string? Status, string? Type,
    DateTimeOffset? From, DateTimeOffset? To, string? SortBy, string? SortDirection);

public sealed record SnapshotIssueFilter(int Page, int PageSize, string? Severity, string? Category, string? Search);

/// <summary>Design gap 6 (additive): severity, category, a last-detected date range [From, To) and sorting.</summary>
public sealed record LifecycleFilter(int Page, int PageSize, string? Classification, string? ReviewStatus, string? Search, string? Severity = null,
    string? Category = null, DateTimeOffset? From = null, DateTimeOffset? To = null, string? SortBy = null, string? SortDirection = null);

/// <summary>Design gap 6: a prepared CSV download (ownership already checked); rows are written when the response is sent.</summary>
public sealed record AuditHistoryExportDto(string FileName, Func<Stream, CancellationToken, Task> WriteAsync);

// ---- DTOs ----

public sealed record AuditHistoryItemDto(
    Guid SnapshotId, Guid AuditId, Guid WebsiteId, string Name, string AuditType, string AuditStatus,
    DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, int PagesScanned, int TotalIssues,
    int NewIssues, int ResolvedIssues, int PersistentIssues, int RegressedIssues,
    decimal? OverallScore, string? RuleSetVersion, DateTimeOffset CreatedAt);

public sealed record SeveritySummaryDto(int Critical, int High, int Medium, int Low);

public sealed record AuditScoresDto(decimal? Overall, decimal? Technical, decimal? Content, decimal? Accessibility, decimal? Performance);

public sealed record CategoryCountDto(string Category, int Count);

public sealed record AuditSnapshotDetailDto(
    AuditHistoryItemDto Audit, SeveritySummaryDto Severity, AuditScoresDto Scores,
    IReadOnlyList<CategoryCountDto> Categories, JsonElement? Summary, JsonElement? Execution,
    IReadOnlyList<IssueLifecycleEventDto> Activity, string DataState);

public sealed record SnapshotIssueDto(Guid FindingId, string Fingerprint, string RuleCode, string? RuleVersion,
    string? Category, string Severity, string? PageUrl, string? Description);

public sealed record SnapshotPageDto(string Url, string Status, int? StatusCode, string? Title, int Depth,
    DateTimeOffset? FetchedAt, string? FinalUrl, string? SkippedReason);

public sealed record SnapshotRecommendationDto(Guid Id, string RuleCode, string? FixType, string? ConfidenceBand,
    string Status, DateTimeOffset GeneratedAt);

public sealed record ComparisonTotals(int FromTotal, int ToTotal, int New, int Resolved, int Persistent, int Regressed);
public sealed record ScoreDifference(string Metric, decimal? From, decimal? To, decimal? Delta);
public sealed record CategoryDifference(string Category, int From, int To, int Delta);
public sealed record PageChange(string Url, string Change);
public sealed record PageChangeSummary(int Added, int Removed, int StatusChanged, int ContentChanged, bool Truncated, IReadOnlyList<PageChange> Items);
/// <summary>One issue of an audit comparison. GAP-05: <see cref="OwnerRuleCode"/> is the code that owns the check today
/// (equal to <see cref="RuleCode"/> unless the issue was recorded under a superseded code).</summary>
public sealed record ComparedIssue(string Fingerprint, string RuleCode, string? Category, string Severity, string? PageUrl, string Classification,
    string? OwnerRuleCode = null);

/// <summary>The deterministic result of comparing two snapshots; stored as JSON next to the pair so a repeat request returns it unchanged.</summary>
public sealed record AuditComparisonResult(
    Guid WebsiteId, Guid FromSnapshotId, Guid ToSnapshotId, string? FromRuleSetVersion, string? ToRuleSetVersion,
    bool RuleSetVersionsDiffer, string? Warning, string DataState, ComparisonTotals Totals,
    IReadOnlyList<ScoreDifference> ScoreDifferences, IReadOnlyList<CategoryDifference> CategoryDifferences,
    PageChangeSummary PageChanges, IReadOnlyList<ComparedIssue> Issues);

public sealed record AuditComparisonDto(Guid Id, DateTimeOffset CreatedAt, AuditComparisonResult Comparison);

public sealed record AuditComparisonListItemDto(Guid Id, Guid WebsiteId, Guid FromSnapshotId, Guid ToSnapshotId,
    bool RuleSetVersionsDiffer, int New, int Resolved, int Persistent, int Regressed, decimal? ScoreDelta, DateTimeOffset CreatedAt);

public sealed record IssueLifecycleItemDto(Guid FindingId, string Fingerprint, string RuleCode, string? PageUrl,
    string Classification, string ReviewStatus, DateTimeOffset FirstDetectedAt, DateTimeOffset LastDetectedAt,
    DateTimeOffset? ResolvedAt, DateTimeOffset? ReappearedAt, Guid? LastCrawlJobId,
    // Design gap 6 (additive): the current finding's severity label and category.
    string? Severity = null, string? Category = null);

public sealed record IssueLifecycleEventDto(Guid Id, Guid WebsiteId, string Fingerprint, Guid FindingId, string RuleCode,
    string? PageUrl, string? PreviousClassification, string NewClassification, string? PreviousReviewStatus,
    string NewReviewStatus, DateTimeOffset FirstDetectedAt, DateTimeOffset LastDetectedAt, DateTimeOffset? ResolvedAt,
    DateTimeOffset? ReappearedAt, Guid? CrawlJobId, Guid? ChangedBy, DateTimeOffset CreatedAt);

public sealed record OverviewPeriodStatsDto(int TotalAudits, int CompletedAudits, int FailedAudits, int CancelledAudits,
    int NewIssues, int ResolvedIssues, int RegressedIssues);

public sealed record TrendPointDto(Guid SnapshotId, DateTimeOffset Date, int TotalIssues, int NewIssues, int ResolvedIssues,
    int RegressedIssues, decimal? OverallScore);

public sealed record DistributionItemDto(string Key, int Count);

public sealed record AuditMonitoringOverviewDto(
    Guid WebsiteId, DateTimeOffset From, DateTimeOffset To, OverviewPeriodStatsDto Current, OverviewPeriodStatsDto? Previous,
    int PersistentIssues, IReadOnlyList<TrendPointDto> Trend, IReadOnlyList<DistributionItemDto> LifecycleDistribution,
    SeveritySummaryDto? SeverityDistribution, string DataState);
