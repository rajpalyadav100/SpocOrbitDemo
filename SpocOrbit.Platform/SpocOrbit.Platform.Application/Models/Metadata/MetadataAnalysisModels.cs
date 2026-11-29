namespace SpocOrbit.Platform.Application.Models.Metadata;

// ---- DG-ON-005 DTOs (camelCase JSON, string enums). "audit" == crawl job. Extra fields are additive. ----

public static class MetadataGroups
{
    public const string Metadata = "Metadata";
    public const string Heading = "Heading";
}

/// <summary>Result of the run endpoint. The analysis is asynchronous: <see cref="Status"/> is "Pending" (queued) or "Running".
/// <see cref="AlreadyInProgress"/> is true when a submission for this audit was already queued, so duplicates never start a second run.</summary>
public sealed record MetadataRunResultDto(Guid AuditId, Guid EvaluationId, string Status, string Message, bool AlreadyInProgress);

public sealed record MetadataIssueTypeCountDto(string RuleCode, string Type, int Count);

/// <summary>Percentages are of the pages analyzed in this audit.</summary>
public sealed record MetadataHeadingStructureDto(int ProperSingleH1, int MultipleH1, int MissingH1, double ProperSingleH1Percent,
    double MultipleH1Percent, double MissingH1Percent);

public sealed record MetadataInsightsDto(double PagesWithTitlePercent, double PagesWithMetaDescriptionPercent, double PagesWithHeadingsPercent,
    int PagesMissingH1, int PagesWithMultipleH1);

/// <summary><see cref="Status"/> is "NotEvaluated", "Pending", "Running", "Completed" or "CompletedWithErrors"; counts are zero unless an
/// analysis completed. <see cref="PagesNotAnalyzed"/> are pages without completed extraction (or redirect sources), reported separately,
/// never as missing metadata. <see cref="Changes"/> is the percentage change versus the previous analyzed audit.</summary>
public sealed record MetadataSummaryDto(Guid WebsiteId, Guid AuditId, string Status, DateTimeOffset? EvaluatedAt, string? RuleSetVersion,
    int TotalPagesAnalyzed, int PagesNotAnalyzed, int PagesWithTitle, int PagesWithMetaDescription, int PagesWithH1, int TotalMetadataIssues,
    int TotalHeadingIssues, IReadOnlyList<MetadataIssueTypeCountDto> MetadataIssuesByType, MetadataHeadingStructureDto HeadingStructure,
    MetadataInsightsDto KeyInsights, IReadOnlyDictionary<string, double>? Changes, string GuidanceNote);

/// <summary>Page row. <see cref="Status"/> (extraction/analysis: Analyzed, Failed, Skipped, Pending, NotExtracted) and <see cref="Indexability"/>
/// are separate fields.</summary>
public sealed record MetadataPageDto(Guid CrawlPageId, string Url, string? Title, string? CanonicalUrl, string Indexability, int IssueCount,
    int? WordCount, DateTimeOffset? LastCrawledAt, string Status, string? ContentType);

/// <summary><see cref="IssueType"/> is "Metadata" or "Heading"; <see cref="IssueKind"/> the stable machine label (for example MissingH1).
/// <see cref="IsGuidance"/> marks length-style rules that are guidance, not a ranking penalty. First/last detected come from the website's
/// persisted findings; <see cref="LastDetectedAt"/> is the time of this audit's analysis.</summary>
public sealed record MetadataIssueDto(Guid Id, string RuleCode, string RuleName, string IssueType, string IssueKind, string Category, string Severity,
    int AffectedPages, double AffectedPercentage, string Status, string? SampleEvidence, string Recommendation, bool IsGuidance,
    DateTimeOffset? FirstDetectedAt, DateTimeOffset? LastDetectedAt);

public sealed record MetadataAffectedPageDto(Guid CrawlPageId, string Url, string? Title, string Indexability, int? WordCount,
    DateTimeOffset? LastCrawledAt, string Evidence, string? Actual, string? Expected);

/// <summary><see cref="PageFactsReference"/> is the API path of the stored page facts the finding was derived from.</summary>
public sealed record MetadataExampleDto(Guid CrawlPageId, string Url, string? Title, string? Actual, string? Expected, string Evidence,
    string PageFactsReference);

public sealed record MetadataRecommendationDto(string RuleCode, string RuleName, string IssueType, string Severity, int AffectedPages,
    string Recommendation, string? LengthGuidance, string RecommendedAction);

public sealed record MetadataIssueHistoryDto(Guid AuditId, DateTimeOffset EvaluatedAt, int AffectedPages, string Status);

public sealed record MetadataIssueDetailDto(MetadataIssueDto Issue, Guid AuditId, string RuleVersion, string Description, MetadataExampleDto? Example,
    MetadataRecommendationDto Recommendation, IReadOnlyList<MetadataIssueHistoryDto> History);

/// <summary>A streamed CSV: the writer runs after the response starts, so ownership is proven before this is returned.</summary>
public sealed record MetadataExportDto(string FileName, Func<Stream, CancellationToken, Task> WriteAsync);

// ---- filters ----

/// <summary>Validated page-list filter. SortBy: url, title, canonical, indexability, issues, wordCount, lastCrawled, status (null = url).
/// IssueCategory: All, Metadata, Heading, None.</summary>
public sealed record MetadataPageFilter(string? Search, string? Status, string? Indexability, string? IssueCategory, string? ContentType,
    string? SortBy = null, bool Descending = false);

/// <summary>Validated issue-list filter. IssueType: All, Metadata, Heading. SortBy: ruleCode, severity, affectedPages, category, status (null = severity then affected pages).</summary>
public sealed record MetadataIssueFilter(string? Search, string? Severity, string? Status, string? Category, string? IssueType, string? RuleCode,
    string? SortBy = null, bool Descending = false);

public static class MetadataExportScopes
{
    public const string Pages = "pages";
    public const string Issues = "issues";
}

// ---- stored evaluation snapshot (seo_metadata_evaluations.results_json) ----

public sealed record MetadataAffectedPage(Guid CrawlPageId, string Url, string Evidence, string? Actual, string? Expected);

public sealed record MetadataRuleResult(string RuleCode, string RuleName, string Group, string IssueKind, string Category, string Severity,
    string RuleVersion, string Description, string Recommendation, bool IsGuidance, int AffectedPages, IReadOnlyList<MetadataAffectedPage> Affected);

/// <summary>Per-page snapshot entry: indexability class plus the metadata (M) and heading (H) issue counts of the audit.</summary>
public sealed record MetadataPageEntry(Guid Id, string Ind, int M, int H);

public sealed record MetadataStats(int PagesAnalyzed, int PagesNotAnalyzed, int PagesWithTitle, int PagesWithMetaDescription, int PagesWithH1,
    int PagesWithHeadings, int SingleH1, int MultipleH1, int MissingH1);

public sealed record MetadataGuidance(int TitleMin, int TitleMax, int DescriptionMin, int DescriptionMax);

public sealed record MetadataEvaluationResults(MetadataStats Stats, IReadOnlyList<MetadataRuleResult> Rules, IReadOnlyList<MetadataPageEntry> Pages,
    IReadOnlyList<string> FailedRules, MetadataGuidance Guidance);

// ---- Dapper rows ----

/// <summary>A crawl page joined with its (optional) page facts. Skipped/failed pages have no facts (<see cref="ExtractionStatus"/> null or not 1).</summary>
public sealed class MetadataPageRow
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? FinalUrl { get; set; }
    public int CrawlStatus { get; set; }
    public int? StatusCode { get; set; }
    public string? ContentType { get; set; }
    public string? SkippedReason { get; set; }
    public string? RedirectChainJson { get; set; }
    public DateTimeOffset? FetchedAt { get; set; }
    public int? ExtractionStatus { get; set; }
    public string? PageTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? CanonicalUrl { get; set; }
    public string? RobotsMeta { get; set; }
    public string? XRobotsTag { get; set; }
    public string? Language { get; set; }
    public string? Viewport { get; set; }
    public int? WordCount { get; set; }
    public string? HeadingsJson { get; set; }
    public string? OpenGraphJson { get; set; }
    public string? SocialMetadataJson { get; set; }
}

public sealed class MetadataEvaluationRow
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public string RuleSetVersion { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int PagesAnalyzed { get; set; }
    public int MetadataIssues { get; set; }
    public int HeadingIssues { get; set; }
    public string? ResultsJson { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>A claimed queued run. Tenant, website and audit come from the stored row, never from a caller.</summary>
public sealed class MetadataWorkItem
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
}

public sealed class MetadataFindingDateRow
{
    public string RuleCode { get; set; } = string.Empty;
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
}
