using System.Text.Json.Serialization;

namespace SpocOrbit.Platform.Application.Models.Performance;

// ---------------------------------------------------------------------------------------------------------------------------------------------------------
// DG-ON-012: page performance and Core Web Vitals. Rows are Dapper models (explicit column aliases); DTOs are the API contract (camelCase JSON, string enums).
// A metric that was not measured is absent or null, never 0.
// ---------------------------------------------------------------------------------------------------------------------------------------------------------

/// <summary>Audit (run) states. One active (Pending or Running) audit per website.</summary>
public static class PerformanceAuditStatuses
{
    public const string Pending = "Pending";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string CompletedWithErrors = "CompletedWithErrors";
    public const string Failed = "Failed";
}

/// <summary>Per page and device provider status inside an audit.</summary>
public static class PerformanceTargetStatuses
{
    public const string Pending = "Pending";
    /// <summary>Score and at least one lab metric were returned.</summary>
    public const string Succeeded = "Succeeded";
    /// <summary>The provider answered but the score or all lab metrics are missing (stored as unavailable, never as zero).</summary>
    public const string Partial = "Partial";
    /// <summary>The provider answered with no usable data for this page.</summary>
    public const string Unavailable = "Unavailable";
    public const string Failed = "Failed";
}

/// <summary>Metric codes stored in <c>seo_page_performance_metrics.metric_code</c>.</summary>
public static class PerformanceMetricCodes
{
    public const string Score = "SCORE";
    public const string Lcp = "LCP";
    public const string Inp = "INP";
    public const string Cls = "CLS";
    public const string Fcp = "FCP";
    public const string Ttfb = "TTFB";
    public const string SpeedIndex = "SI";
    /// <summary>DG-ON-012: Total Blocking Time (Lab only), the lab proxy for INP: Lighthouse cannot measure INP because it does not interact with the page.</summary>
    public const string Tbt = "TBT";

    public static readonly IReadOnlyList<string> All = new[] { Score, Lcp, Inp, Cls, Fcp, Ttfb, SpeedIndex, Tbt };
    /// <summary>Metrics that appear in the page-wise list.</summary>
    public static readonly IReadOnlyList<string> Vitals = new[] { Lcp, Inp, Cls };
}

public sealed class PerformanceAuditRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string Scope { get; set; } = "Website";
    public string Devices { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Status { get; set; } = PerformanceAuditStatuses.Pending;
    public int TargetsTotal { get; set; }
    public int TargetsDone { get; set; }
    public int TargetsFailed { get; set; }
    public string? ErrorCode { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class PerformanceWorkItem
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public int AttemptCount { get; set; }
}

/// <summary>A crawled page that may be measured. Joined to its crawl job, so the tenant is proven by the query.</summary>
public sealed class PerformancePageRow
{
    public Guid CrawlPageId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string Url { get; set; } = string.Empty;
}

/// <summary>Progress counters of an audit's targets (Pending = not yet measured; Failed = the provider call failed).</summary>
public sealed class PerformanceTargetCounts
{
    public int Total { get; set; }
    public int Pending { get; set; }
    public int Failed { get; set; }
}

/// <summary>One page and device inside an audit (a unit of provider work).</summary>
public sealed class PerformanceTargetRow
{
    public Guid Id { get; set; }
    public Guid AuditId { get; set; }
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public string Status { get; set; } = PerformanceTargetStatuses.Pending;
    public int AttemptCount { get; set; }
}

/// <summary>A target to create when an audit is queued.</summary>
public sealed record PerformanceTargetInsert(Guid CrawlPageId, string PageUrl, string Device);

public sealed class PerformanceMetricRow
{
    public Guid Id { get; set; }
    public Guid AuditId { get; set; }
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string MeasurementType { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string? ProviderVersion { get; set; }
    public string Device { get; set; } = string.Empty;
    public string MetricCode { get; set; } = string.Empty;
    public string MetricName { get; set; } = string.Empty;
    public decimal MetricValue { get; set; }
    public string MetricUnit { get; set; } = string.Empty;
    public string? Rating { get; set; }
    public DateTimeOffset MeasuredAt { get; set; }
    public string? TestConditions { get; set; }
}

/// <summary>One row of the page-wise list: the latest (or the audit's) measurement of one page, device and measurement type with its Core Web Vitals pivoted.</summary>
public sealed class PerformancePageListRow
{
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public Guid AuditId { get; set; }
    public string Device { get; set; } = string.Empty;
    public string MeasurementType { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public DateTimeOffset MeasuredAt { get; set; }
    public decimal? Score { get; set; }
    public decimal? Lcp { get; set; }
    public decimal? Inp { get; set; }
    public decimal? Cls { get; set; }
    /// <summary>Worst rating of LCP, INP and CLS: 1 Good, 2 NeedsImprovement, 3 Poor; null when none of them is available.</summary>
    public int? RatingRank { get; set; }
}

public sealed class PerformanceMetricSummaryRow
{
    public string MeasurementType { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public string MetricCode { get; set; } = string.Empty;
    public string MetricUnit { get; set; } = string.Empty;
    public decimal? Average { get; set; }
    public int Samples { get; set; }
    public int Good { get; set; }
    public int NeedsImprovement { get; set; }
    public int Poor { get; set; }
}

public sealed class PerformanceTrendRow
{
    public Guid AuditId { get; set; }
    public DateTimeOffset MeasuredAt { get; set; }
    public string Device { get; set; } = string.Empty;
    public decimal? AverageScore { get; set; }
}

/// <summary>DG-ON-012: one Core Web Vitals aggregate (average of the latest value per page) for a metric, device, Lab/Field and provider. Rows are never merged across measurement types or providers.</summary>
public sealed class PerformanceCwvCardRow
{
    public string MetricCode { get; set; } = string.Empty;
    public string MeasurementType { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string MetricUnit { get; set; } = string.Empty;
    public decimal? Average { get; set; }
    public int Samples { get; set; }
    public DateTimeOffset? MeasuredAt { get; set; }
}

/// <summary>DG-ON-012: one Core Web Vitals trend point: the average of a metric over one audit, per device, Lab/Field and provider.</summary>
public sealed class PerformanceCwvTrendRow
{
    public string MetricCode { get; set; } = string.Empty;
    public string MeasurementType { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string MetricUnit { get; set; } = string.Empty;
    public Guid AuditId { get; set; }
    public DateTimeOffset MeasuredAt { get; set; }
    public decimal? Average { get; set; }
}

public sealed class PerformanceTargetStatusRow
{
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? ErrorCode { get; set; }
    public DateTimeOffset? MeasuredAt { get; set; }
}

public sealed class PerformanceIssueRow
{
    public Guid Id { get; set; }
    public Guid AuditId { get; set; }
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
    public string RuleVersion { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    /// <summary>"Detected" (observed in the measurement) or "Opportunity" (a provider estimate of possible savings).</summary>
    public string Kind { get; set; } = string.Empty;
    public string? MetricCode { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string? EvidenceJson { get; set; }
    public string Source { get; set; } = string.Empty;
    public decimal? SavingsMs { get; set; }
    public decimal? SavingsBytes { get; set; }
    public DateTimeOffset DetectedAt { get; set; }
}

public sealed class PerformanceRecommendationRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public Guid? IssueId { get; set; }
    public string? MetricCode { get; set; }
    public string Category { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string Effort { get; set; } = string.Empty;
    public decimal? EstimatedSavingsMs { get; set; }
    public decimal? EstimatedSavingsBytes { get; set; }
    public string Source { get; set; } = "Rule";
    public string Status { get; set; } = "Pending";
    public string? AiExplanationJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Insert shape for a recommendation (the fingerprint makes regeneration idempotent per audit, page and rule).</summary>
public sealed record PerformanceRecommendationInsert(Guid WebsiteId, Guid AuditId, Guid CrawlPageId, string PageUrl, Guid? IssueId, string? MetricCode, string Category, string RuleCode,
    string Title, string Description, string SuggestedAction, string Priority, string Effort, decimal? EstimatedSavingsMs, decimal? EstimatedSavingsBytes, string Fingerprint);

public sealed record PerformanceMetricInsert(Guid AuditId, Guid CrawlPageId, string PageUrl, string MeasurementType, string Provider, string? ProviderVersion, string Device,
    string MetricCode, string MetricName, decimal MetricValue, string MetricUnit, string? Rating, DateTimeOffset MeasuredAt, string? TestConditions);

public sealed record PerformanceIssueInsert(Guid AuditId, Guid CrawlPageId, string PageUrl, string Device, string RuleCode, string RuleVersion, string Title, string Kind,
    string? MetricCode, string Severity, string? EvidenceJson, string Source, decimal? SavingsMs, decimal? SavingsBytes, DateTimeOffset DetectedAt);

// ---- filters ----

public sealed record PerformancePageFilter(Guid? AuditId, string? Search, string? Device, string? Source, string? MeasurementType, string? Rating, string? Metric,
    DateTimeOffset? From, DateTimeOffset? To, string? SortBy, bool Descending);

public sealed record PerformanceMetricFilter(Guid? AuditId, string? Device, string? MeasurementType, string? Metric, DateTimeOffset? From, DateTimeOffset? To);

/// <summary>Filters of the Core Web Vitals screen. <c>AuditId</c> scopes the cards to that audit (the date range then applies to the trend only); <c>PageId</c> is a crawl page id.</summary>
public sealed record PerformanceCwvFilter(Guid? AuditId, Guid? PageId, string? Device, string? MeasurementType, DateTimeOffset? From, DateTimeOffset? To);

public sealed record PerformanceRecommendationFilter(Guid? AuditId, Guid? PageId, string? Category, string? Priority, string? Status, string? Metric, string? Source, string? Search);

/// <summary>Input of an audit request. Null page ids means every eligible crawled page; null devices means Mobile and Desktop.</summary>
public sealed record PerformanceStartInput(Guid? CrawlJobId, IReadOnlyList<Guid>? PageIds, IReadOnlyList<string>? Devices);

// ---- DTOs ----

public sealed record PerformanceAuditTargetDto(Guid PageId, string PageUrl, string Device, string Status, string? ErrorCode, DateTimeOffset? MeasuredAt);

/// <summary>An audit in the shape the frontend reads (<c>PerfAudit</c>: id, status Queued/Running/Completed/Partial/Failed, device Mobile/Desktop/Both, progress) plus the provider and
/// per page/device detail. Returned by the start, get and list audit endpoints.</summary>
public sealed record PerformanceAuditDto(Guid Id, string Status, string Device, DateTimeOffset RequestedAt, DateTimeOffset? CompletedAt, int? ProgressPercent, int? PagesAnalyzed,
    string? FailureReason, Guid WebsiteId, Guid CrawlJobId, string Scope, string Provider, int MeasurementsTotal, int MeasurementsDone, int MeasurementsFailed, DateTimeOffset? StartedAt,
    IReadOnlyList<PerformanceAuditTargetDto> Targets);

public sealed record PerformanceMetricDto(string MetricCode, string MetricName, string MeasurementType, string Device, decimal? Value, string? Unit, string? Rating, string Source,
    string? SourceVersion, DateTimeOffset? MeasuredAt, bool IsStale, bool Available);

public sealed record PerformanceMetricSummaryDto(string MeasurementType, string Device, string MetricCode, string? Unit, decimal? Average, int Samples, int Good, int NeedsImprovement, int Poor);

public sealed record PerformanceTrendPointDto(Guid AuditId, DateTimeOffset MeasuredAt, string Device, decimal? AverageScore);

/// <summary>One Core Web Vitals card (LCP, INP or CLS). The nullable fields are always written (explicit null, never omitted): a missing value is "unavailable", never 0.</summary>
public sealed record PerformanceCwvCardDto(
    string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] decimal? Value,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Unit,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Rating,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Source,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Device,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? MeasurementType,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? MeasuredAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? UnavailableReason);

public sealed record PerformanceCwvPointDto(DateTimeOffset At, [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] decimal? Value);

/// <summary>One trend line: a single device, Lab/Field type and provider, so incompatible measurements are never drawn as one line.</summary>
public sealed record PerformanceCwvSeriesDto(string Key, string Label, string Device, string MeasurementType, string Source,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Unit, IReadOnlyList<PerformanceCwvPointDto> Points);

/// <summary>Core Web Vitals screen payload: <c>cards</c> and <c>trends</c> are keyed by metric code (LCP, INP, CLS).</summary>
public sealed record PerformanceCwvDto(Guid WebsiteId, Guid? AuditId, IReadOnlyDictionary<string, PerformanceCwvCardDto> Cards, IReadOnlyDictionary<string, IReadOnlyList<PerformanceCwvSeriesDto>> Trends);

public sealed record PerformanceOverviewDto(Guid WebsiteId, Guid? AuditId, string Status, string? Provider, DateTimeOffset? LastMeasuredAt, bool IsStale, bool ProviderConfigured,
    int PagesMeasured, decimal? AverageScoreMobile, decimal? AverageScoreDesktop, IReadOnlyList<PerformanceMetricSummaryDto> Metrics, IReadOnlyList<PerformanceTrendPointDto> Trend,
    int OpenIssues, int Recommendations);

public sealed record PerformancePageListItemDto(Guid PageId, string PageUrl, Guid AuditId, string Device, string MeasurementType, string Source, DateTimeOffset MeasuredAt, bool IsStale,
    decimal? Score, decimal? Lcp, decimal? Inp, decimal? Cls, string? Rating);

public sealed record PerformancePageDetailDto(Guid PageId, string PageUrl, Guid? AuditId, DateTimeOffset? LastMeasuredAt, bool IsStale, IReadOnlyList<PerformanceMetricDto> Metrics,
    int IssueCount, int RecommendationCount, IReadOnlyList<PerformanceAuditTargetDto> Status);

public sealed record PerformanceIssueDto(Guid Id, Guid AuditId, Guid PageId, string PageUrl, string Device, string RuleCode, string Title, string Kind, string? Metric, string Severity,
    string Source, string? Evidence, decimal? EstimatedSavingsMs, decimal? EstimatedSavingsBytes, DateTimeOffset DetectedAt);

public sealed record PerformanceExplanationDto(string Explanation, string? Approach, IReadOnlyList<string> Steps, string? CodeExample, string? ExpectedImpact,
    IReadOnlyList<PerformanceResourceDto> Resources);

public sealed record PerformanceResourceDto(string Title, string Url);

public sealed record PerformanceRecommendationDto(Guid Id, Guid WebsiteId, Guid AuditId, Guid PageId, string PageUrl, Guid? IssueId, string? Metric, string Category, string RuleCode,
    string Title, string Description, string SuggestedAction, string Priority, string Effort, decimal? EstimatedSavingsMs, decimal? EstimatedSavingsBytes, string ExpectedImpactNote,
    string Source, string Status, PerformanceExplanationDto? AiExplanation, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record PerformanceGenerateResultDto(Guid AuditId, int Created, int Existing, int Issues);

public sealed record PerformanceExplainDto(Guid RecommendationId, PerformanceExplanationDto Explanation, bool IsAiSuggestion, bool Reused, int CreditsUsed, string Notice);
