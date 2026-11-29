namespace SpocOrbit.Platform.Application.Models.Content;

// ---- DG-ON-006 DTOs (camelCase JSON, string enums). "audit" == crawl job. Extra fields are additive. ----

public static class ContentIssueStatuses
{
    public const string Open = "Open";
    public const string Ignored = "Ignored";
    public const string Resolved = "Resolved";

    /// <summary>GAP-18: values a member may set (the unified issue status set).</summary>
    public static readonly string[] Settable = AuditHistory.IssueStatuses.Settable;
}

public static class ContentExportScopes
{
    public const string Pages = "pages";
    public const string Issues = "issues";
}

/// <summary>Result of the run endpoint. The analysis is asynchronous: <see cref="Status"/> is "Pending" or "Running".
/// <see cref="AlreadyInProgress"/> is true when a submission for this audit was already queued, so duplicates never start a second run.</summary>
public sealed record ContentRunResultDto(Guid AuditId, Guid RunId, string Status, string Message, bool AlreadyInProgress);

public sealed record ContentIssueTypeCountDto(string RuleCode, string Type, string Category, int Count);

public sealed record ContentCategoryCountDto(string Category, int Count);

public sealed record ContentDistributionDto(int Good, int NeedsImprovement, int Poor, double GoodPercent, double NeedsImprovementPercent, double PoorPercent);

public sealed record ContentInsightsDto(double PagesWithSufficientContentPercent, double PagesMeetingQualityPercent, int SimilarityCandidates,
    int ThinContentPages, double PagesWithTargetContextPercent);

/// <summary><see cref="Status"/> is "NotEvaluated", "Pending", "Running", "Completed" or "CompletedWithErrors". Counts are zero unless an analysis
/// completed. <see cref="PagesNotAnalyzed"/> (failed, skipped, redirected or pending extraction) are never reported as thin content.
/// <see cref="PagesAwaitingReextraction"/> have facts from an older extractor without main text. <see cref="RelevanceStatus"/> is "Unavailable" while no
/// target context is mapped (CONTENT-004/005 then produce nothing). <see cref="ContentQualityScore"/> is the average page score (0-100).</summary>
public sealed record ContentSummaryDto(Guid WebsiteId, Guid AuditId, string Status, DateTimeOffset? EvaluatedAt, string? RuleSetVersion,
    int TotalPagesAnalyzed, int PagesNotAnalyzed, int PagesAwaitingReextraction, int PagesWithMainContent, int SimilarityCandidates, int ThinContentPages,
    int PagesWithTargetContext, double? ContentQualityScore, string RelevanceStatus, IReadOnlyList<ContentIssueTypeCountDto> IssuesByType,
    IReadOnlyList<ContentCategoryCountDto> IssuesByCategory, ContentDistributionDto QualityDistribution, ContentInsightsDto KeyInsights,
    IReadOnlyDictionary<string, int> IssuesBySeverity, IReadOnlyDictionary<string, int> IssuesByStatus, IReadOnlyDictionary<string, double>? Changes,
    string GuidanceNote, ContentKpisDto Kpis, IReadOnlyList<ContentCategoryLabelDto> Categories, IReadOnlyList<ContentDistributionItemDto> Distribution,
    IReadOnlyList<ContentInsightDto> Insights, IReadOnlyList<ContentRuleRefDto> Rules, ContentTabCountsDto TabCounts);

/// <summary>A dashboard card: <see cref="Percent"/> is a share of analyzed pages and <see cref="Change"/> the % change versus the previous audit (null when unknown).</summary>
public sealed record ContentKpiDto(double Value, double? Percent, double? Change);

public sealed record ContentKpisDto(ContentKpiDto PagesAnalyzed, ContentKpiDto PagesWithMainContent, ContentKpiDto SimilarityCandidates,
    ContentKpiDto ThinContentPages, ContentKpiDto PagesWithTargetContext, ContentKpiDto ContentQualityScore);

public sealed record ContentCategoryLabelDto(string Category, string Label, int Count);

/// <summary><see cref="Quality"/> is Good, NeedsImprovement or Poor.</summary>
public sealed record ContentDistributionItemDto(string Quality, int Pages, double Percentage);

/// <summary><see cref="Tone"/> is success, warning or info.</summary>
public sealed record ContentInsightDto(string Tone, string Text);

public sealed record ContentRuleRefDto(string RuleCode, string RuleName);

public sealed record ContentTabCountsDto(int Issues, int Pages, int Similarity, int Recommendations);

/// <summary><see cref="Status"/>: Analyzed, Failed, Skipped, Pending, NotExtracted or NeedsReextraction.</summary>
public sealed record ContentPageDto(Guid CrawlPageId, string Url, string? Title, string PageType, int? WordCount, double? QualityScore, int IssueCount,
    string Status, DateTimeOffset? LastCrawledAt, string? Language, Guid? SimilarityGroupId);

/// <summary>A review candidate, not a penalty. <see cref="Kind"/> is "Identical" or "Near".</summary>
public sealed record ContentSimilarityDto(Guid PrimaryPageId, string PrimaryUrl, Guid SimilarPageId, string SimilarUrl, double Score, string Kind);

public sealed record ContentIssueDto(Guid Id, string RuleCode, string RuleName, string IssueKind, string Category, string Severity, int AffectedPages,
    double AffectedPercentage, string Status, string? SampleEvidence, string Recommendation, bool IsGuidance, DateTimeOffset? FirstDetectedAt,
    DateTimeOffset? LastDetectedAt);

public sealed record ContentAffectedPageDto(Guid CrawlPageId, string Url, string? Title, string PageType, int? WordCount, DateTimeOffset? LastCrawledAt,
    string Evidence, string? Actual, string? Expected, double? Similarity, string? RelatedUrl);

public sealed record ContentExampleDto(Guid CrawlPageId, string Url, string Evidence, string? Actual, string? Expected, double? Similarity, string? RelatedUrl);

/// <summary>One piece of evidence. For similarity rules <see cref="PrimarySample"/> and <see cref="RelatedSample"/> are short matching excerpts of the two
/// pages' main content (never full pages).</summary>
public sealed record ContentEvidenceItemDto(Guid CrawlPageId, string Url, string Evidence, string? Actual, string? Expected, double? Similarity,
    string? RelatedUrl, string? PrimarySample, string? RelatedSample);

public sealed record ContentEvidenceDto(Guid IssueId, string RuleCode, string Note, IReadOnlyList<ContentEvidenceItemDto> Items);

public sealed record ContentRecommendationDto(string RuleCode, string RuleName, string Severity, int AffectedPages, string Recommendation, string RecommendedAction);

public sealed record ContentIssueHistoryDto(Guid AuditId, DateTimeOffset EvaluatedAt, int AffectedPages, string Status);

public sealed record ContentIssueDetailDto(ContentIssueDto Issue, Guid AuditId, string RuleVersion, string Description, ContentExampleDto? Example,
    ContentRecommendationDto Recommendation, IReadOnlyList<ContentIssueHistoryDto> History);

/// <summary><see cref="FindingsUpdated"/> is the number of persisted findings of the rule whose status changed.</summary>
public sealed record ContentStatusUpdateDto(Guid IssueId, string RuleCode, string Status, int FindingsUpdated);

/// <summary>A streamed CSV: the writer runs after the response starts, so ownership is proven before this is returned.</summary>
public sealed record ContentExportDto(string FileName, Func<Stream, CancellationToken, Task> WriteAsync);

// ---- filters ----

/// <summary>SortBy: url, title, pageType, wordCount, score, issues, lastCrawled, status (null = url). IssueState: All, WithIssues, None.</summary>
public sealed record ContentPageFilter(string? Search, string? Status, string? PageType, string? IssueState, string? SortBy = null, bool Descending = false);

/// <summary>SortBy: ruleCode, severity, affectedPages, category, status (null = severity then affected pages).</summary>
public sealed record ContentIssueFilter(string? Search, string? Severity, string? Status, string? Category, string? RuleCode, string? SortBy = null,
    bool Descending = false);

public sealed record ContentSimilarityFilter(string? Search, double? MinScore, string? Kind);

// ---- stored evaluation snapshot (seo_content_analysis_runs.results_json) ----

public sealed record ContentAffectedPage(Guid CrawlPageId, string Url, string Evidence, string? Actual, string? Expected, double? Score, string? RelatedUrl,
    Guid? RelatedPageId);

public sealed record ContentRuleResult(string RuleCode, string RuleName, string IssueKind, string Category, string Severity, string RuleVersion,
    string Description, string Recommendation, bool IsGuidance, int AffectedPages, IReadOnlyList<ContentAffectedPage> Affected);

/// <summary>Per-page snapshot entry: page type, word count, quality score (0-100), issue count and similarity group.</summary>
public sealed record ContentPageEntry(Guid Id, string Type, int Words, double Score, int Issues, Guid? Group);

public sealed record ContentGroupMember(Guid Id, string Url);

public sealed record ContentStats(int PagesAnalyzed, int PagesNotAnalyzed, int PagesAwaitingReextraction, int PagesWithTargetContext, int ThinPages,
    int Good, int NeedsImprovement, int Poor, double? AverageScore);

public sealed record ContentEvaluationResults(ContentStats Stats, IReadOnlyList<ContentRuleResult> Rules, IReadOnlyList<ContentPageEntry> Pages,
    IReadOnlyList<ContentSimilarityDto> NearPairs, IReadOnlyList<IReadOnlyList<ContentGroupMember>> ExactGroups, IReadOnlyList<string> FailedRules,
    bool RelevanceAvailable);

// ---- Dapper rows ----

/// <summary>A crawl page joined with its (optional) page facts. Skipped/failed pages have no facts (<see cref="ExtractionStatus"/> null or not 1).</summary>
public sealed class ContentPageRow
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
    public int? WordCount { get; set; }
    public string? MainContentText { get; set; }
    public string? HeadingsJson { get; set; }
    public string? StructuredDataJson { get; set; }
}

public sealed class ContentRunRow
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public string RuleSetVersion { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int PagesAnalyzed { get; set; }
    public int IssueCount { get; set; }
    public string? ResultsJson { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>A claimed queued run. Tenant, website and audit come from the stored row, never from a caller.</summary>
public sealed class ContentWorkItem
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
}

public sealed class ContentFindingDateRow
{
    public string RuleCode { get; set; } = string.Empty;
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
}

/// <summary>Normalized per-page metrics written to <c>seo_page_content_analysis</c>. Hashes are lowercase hex; no content is stored.</summary>
public sealed record ContentPageAnalysisRow(Guid CrawlPageId, string? ContentHash, string? LanguageCode, int? WordCount, int? CharacterCount,
    int? ParagraphCount, int? HeadingCount, bool? IsThin, bool? IsDuplicate, string? DuplicateGroupHash, int ExtractionStatus, string? ContentType,
    Guid? SimilarityGroupId, double? QualityScore);
