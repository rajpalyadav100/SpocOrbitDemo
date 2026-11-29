namespace SpocOrbit.Platform.Application.Models.Recommendations;

// ---- BE-ON-011 contracts. Shapes mirror devgrowth/SpocOrbit-web src/types/recommendations.ts (camelCase JSON, string enums). ----

/// <summary>The AI suggestion text kept with a recommendation (what the user saved). Never published; approval does not apply it to the website.</summary>
public sealed record StoredAiSuggestion(string? Title, string? MetaDescription, string? Content, string? Explanation, DateTimeOffset GeneratedAt);

/// <summary>The AI suggestion text a client submits when saving; the server sanitizes it and stamps the time.</summary>
public sealed record AiSuggestionInput(string? Title, string? MetaDescription, string? Content);

/// <summary>The editable content of a recommendation; this is what one saved version snapshots.</summary>
public sealed record RecommendationContent(
    string Title,
    string? Description,
    string? SuggestedAction,
    string? Details,
    string RecommendationType,
    string Priority,
    IReadOnlyList<string> Tags,
    StoredAiSuggestion? AiSuggestion = null);

public sealed record RecIdeaDto(string Type, string Label);

public sealed record RecAiSuggestionDto(
    string? Title,
    string? MetaDescription,
    string? Content,
    IReadOnlyList<RecIdeaDto> AdditionalIdeas,
    string? Explanation,
    string Source,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<string> EvidenceRefs);

public sealed record RecommendationListItemDto(
    Guid Id,
    string PageUrl,
    string Title,
    string Type,
    string Priority,
    string Status,
    string Source,
    DateTimeOffset UpdatedAt,
    bool HasSuggestion,
    IReadOnlyList<string> AllowedActions);

public sealed record RecommendationDetailDto(
    Guid Id,
    string PageUrl,
    string Title,
    string Type,
    string Priority,
    string Status,
    string Source,
    DateTimeOffset UpdatedAt,
    bool HasSuggestion,
    IReadOnlyList<string> AllowedActions,
    Guid? AuditId,
    string Description,
    string? SuggestedAction,
    string? ExpectedImpact,
    string? CurrentTitle,
    string? CurrentMetaDescription,
    DateTimeOffset CreatedAt,
    string? Notes,
    Guid? AssigneeId,
    IReadOnlyList<string> Tags,
    RecAiSuggestionDto? AiSuggestion,
    IReadOnlyList<string> AllowedStatuses,
    IReadOnlyList<Guid> LinkedEvidenceIds,
    IReadOnlyList<Guid> LinkedIssueIds,
    int Version);

/// <summary>A prepared CSV download (file name and a writer), consumed by the controller's CSV result.</summary>
public sealed record RecommendationExportDto(string FileName, Func<Stream, CancellationToken, Task> WriteAsync);

public sealed record RecommendationCopyDto(Guid RecommendationId, string Text);

public sealed record RecommendationFilter(
    Guid WebsiteId,
    Guid? CrawlJobId,
    string? Search,
    string? Type,
    string? Priority,
    string? Status,
    string? Source,
    Guid? AssignedUserId,
    DateTimeOffset? CreatedFrom,
    DateTimeOffset? CreatedTo,
    DateTimeOffset? UpdatedFrom,
    DateTimeOffset? UpdatedTo,
    string? SortBy,
    bool Descending,
    string? Tag = null); // GAP-31: exact tag match (case-insensitive), null = no tag filter

public sealed record RecDistributionItemDto(string Key, string Label, long Count);

public sealed record RecInsightDto(string Severity, string Text);

public sealed record AiUsageFeatureDto(string Feature, long Credits, double Percent);

/// <summary>AI plan, credits, reset date and per-feature usage (also embedded in the overview, where ByFeature is simply extra).</summary>
public sealed record AiUsageDetailDto(
    long Used,
    long Total,
    long Remaining,
    double Percent,
    string? Plan,
    DateTimeOffset? ResetsAt,
    bool CanUpgrade,
    IReadOnlyList<AiUsageFeatureDto> ByFeature);

public sealed record RecommendationOverviewDto(
    long Total,
    long Approved,
    long InReview,
    long Pending,
    long Dismissed,
    long Completed,
    IReadOnlyList<RecDistributionItemDto> ByType,
    IReadOnlyList<RecDistributionItemDto> ByPriority,
    IReadOnlyList<RecInsightDto> Insights,
    AiUsageDetailDto? AiUsage,
    bool CanCreate,
    bool CanGenerate);

public sealed record GenerateRuleRecommendationsResultDto(Guid WebsiteId, Guid AuditId, int Created, int AlreadyExisting, int UnmappedFindings);

// ---- inputs (service layer) ----

public sealed record CreateRecommendationInput(
    Guid WebsiteId,
    Guid? AuditId,
    string PageUrl,
    string Type,
    string Priority,
    string Title,
    string? Notes,
    string? Status,
    Guid? AssigneeId,
    IReadOnlyList<string>? Tags,
    bool CreateFixTask,
    IReadOnlyList<Guid>? FindingIds,
    AiSuggestionInput? AiSuggestion);

public sealed record UpdateRecommendationInput(
    string? Type,
    string? Priority,
    string Title,
    string? Notes,
    string? Status,
    Guid? AssigneeId,
    IReadOnlyList<string>? Tags,
    bool CreateFixTask,
    IReadOnlyList<Guid>? FindingIds,
    AiSuggestionInput? AiSuggestion);

public sealed record BulkRecommendationInput(Guid WebsiteId, string Action, IReadOnlyList<Guid> Ids, string? Priority, string? Status);

public sealed record BulkItemResultDto(Guid Id, bool Success, string? Error);

public sealed record BulkRecommendationResultDto(int Total, int Succeeded, int Failed, IReadOnlyList<BulkItemResultDto> Results);

// ---- evidence / related issues ----

public sealed record RecFindingDto(
    Guid Id,
    string Title,
    string RuleCode,
    string Severity,
    string Status,
    string PageUrl,
    DateTimeOffset? LastDetectedAt,
    string? Description,
    string? Value,
    string? IssuePath);

public sealed record RecFactDto(string Label, string? Value);

public sealed record RecHeadingDto(string Level, string Text);

/// <summary>No performance provider is integrated, so no metric is ever returned (the list is empty, never zero values).</summary>
public sealed record RecPerformanceMetricDto(string Name, double? Value, string? Unit, string? Source, string? Device, DateTimeOffset? MeasuredAt, string Kind);

public sealed record RecEvidenceDto(
    string PageUrl,
    DateTimeOffset? CrawledAt,
    IReadOnlyList<RecFactDto> PageFacts,
    IReadOnlyList<RecHeadingDto> Headings,
    IReadOnlyList<RecFindingDto> Findings,
    IReadOnlyList<RecPerformanceMetricDto> PerformanceMetrics);

// ---- versions / activity ----

public sealed record RecVersionDto(
    Guid Id,
    int VersionNumber,
    string? Summary,
    string? Preview,
    string? ChangedBy,
    DateTimeOffset ChangedAt,
    string Source,
    string Status,
    bool IsCurrent,
    bool CanRestore);

public sealed record RecFieldChangeDto(string Field, string? Previous, string? Updated);

public sealed record RecVersionCompareDto(RecVersionDto From, RecVersionDto To, string? Summary, IReadOnlyList<RecFieldChangeDto> Fields);

public sealed record RecActivityDto(Guid Id, string Kind, string? Actor, DateTimeOffset At);

// ---- AI ----

public sealed record AiOutlineItem(int Level, string Text);
public sealed record AiSection(string Heading, string Body);
public sealed record AiFaq(string Question, string Answer);
public sealed record AiLinkSuggestion(string AnchorText, string TargetUrl, string Reason);

/// <summary>Structured AI output. Which members are populated depends on the generation type; always a suggestion, never published content.</summary>
public sealed record AiSuggestionDto(
    string? Title,
    string? MetaDescription,
    IReadOnlyList<AiOutlineItem>? Outline,
    IReadOnlyList<AiSection>? Sections,
    IReadOnlyList<AiFaq>? Faqs,
    IReadOnlyList<AiLinkSuggestion>? Links,
    string? Explanation);

public sealed record AiGenerateInput(
    Guid WebsiteId,
    Guid? AuditId,
    string PageUrl,
    string GenerationType,
    IReadOnlyList<string>? Keywords,
    string? Context,
    string? Prompt,
    string? Tone,
    string? Length,
    bool IncludePageFacts,
    Guid? RecommendationId,
    string? IdempotencyKey);

public sealed record AiGenerateResultDto(
    string Type,
    string? Title,
    string? MetaDescription,
    string Content,
    string? Explanation,
    IReadOnlyList<string> SupportingFacts,
    int CreditsUsed,
    DateTimeOffset GeneratedAt,
    bool IsSuggestion,
    Guid GenerationId,
    string? Model,
    long? RemainingCredits,
    bool ReusedFromRetry,
    AiSuggestionDto? Structured);

public sealed record AiExplainDto(string Explanation, Guid GenerationId, int CreditsUsed);

public sealed record AiUsageHistoryItemDto(Guid Id, DateTimeOffset Date, string Feature, int Credits, string? PageUrl, string? Status);

// ---- settings ----

public sealed record RecSettingsDto(
    bool EnableRules,
    bool EnableAi,
    string DefaultStatus,
    string DefaultPriority,
    Guid? DefaultAssigneeId,
    bool CreateFixTaskByDefault,
    bool ShowAiUsage,
    int MaxAiPerDay,
    long? MaxAiPerDayLimit,
    IReadOnlyList<string> AllowedModels,
    IReadOnlyList<string> AvailableModels,
    decimal Temperature,
    bool IncludePageFacts,
    bool SupportsAssignee,
    bool SupportsFixTask,
    bool CanEdit);

// ---- Dapper rows ----

public sealed class RecommendationRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid? CrawlJobId { get; set; }
    public Guid? CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string RecommendationType { get; set; } = string.Empty;
    public string? RuleCode { get; set; }
    public string Priority { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? SuggestedAction { get; set; }
    public string? Details { get; set; }
    public string? TagsJson { get; set; }
    public string? FindingIdsJson { get; set; }
    public string? EvidenceJson { get; set; }
    public string? AiSuggestionJson { get; set; }
    public Guid? AssignedUserId { get; set; }
    public byte[]? Fingerprint { get; set; }
    public int CurrentVersion { get; set; }
    public Guid? CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>A shallow copy used to build the new state of a record before it is saved.</summary>
    public RecommendationRow Clone() => (RecommendationRow)MemberwiseClone();
}

public sealed class RecommendationVersionRow
{
    public Guid Id { get; set; }
    public Guid RecommendationId { get; set; }
    public int VersionNumber { get; set; }
    public string? PreviousJson { get; set; }
    public string ContentJson { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ChangeSummary { get; set; } = string.Empty;
    public string ChangeSource { get; set; } = string.Empty;
    public Guid? ChangedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public Guid? AiGenerationId { get; set; }
}

public sealed class RecommendationAuditRow
{
    public Guid Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid? ActorUserId { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

/// <summary>The version and audit rows written in the same transaction as a recommendation insert/update.</summary>
public sealed record RecommendationVersionWrite(
    Guid VersionId,
    int VersionNumber,
    string? PreviousJson,
    string ContentJson,
    string Status,
    string Summary,
    string ChangeSource,
    Guid? ChangedBy,
    DateTimeOffset ChangedAt,
    Guid? AiGenerationId,
    string AuditAction,
    string? AuditDetails);

public sealed class PageContextRow
{
    public Guid CrawlPageId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string Url { get; set; } = string.Empty;
    public DateTimeOffset? CrawledAt { get; set; }
    public string? PageTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? HeadingsJson { get; set; }
    public int? WordCount { get; set; }
    public bool HasPageFacts { get; set; }
}

public sealed class FindingRow
{
    public Guid Id { get; set; }
    public Guid? CrawlJobId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? Evidence { get; set; }
    public string? Description { get; set; }
    public int Status { get; set; }
    public DateTimeOffset? LastSeenAt { get; set; }
}

/// <summary>A finding of a crawl joined to the crawled page it applies to (and that page's current facts).</summary>
public sealed class RuleInputRow
{
    public Guid FindingId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string? Evidence { get; set; }
    public string? Description { get; set; }
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string? PageTitle { get; set; }
    public string? MetaDescription { get; set; }
}

public sealed class RecommendationCountsRow
{
    public long Total { get; set; }
    public long Pending { get; set; }
    public long InReview { get; set; }
    public long Approved { get; set; }
    public long Dismissed { get; set; }
    public long Completed { get; set; }
}

public sealed class CountRow
{
    public string Key { get; set; } = string.Empty;
    public long Count { get; set; }
}

public sealed class RecommendationSettingsRow
{
    public bool RuleBasedEnabled { get; set; }
    public bool AiEnabled { get; set; }
    public string DefaultStatus { get; set; } = "Pending";
    public string DefaultPriority { get; set; } = "Medium";
    public Guid? DefaultAssigneeId { get; set; }
    public bool CreateFixTaskDefault { get; set; }
    public bool ShowAiUsage { get; set; }
    public int? MaxAiCreditsPerDay { get; set; }
    public string? AllowedModelsJson { get; set; }
    public decimal Temperature { get; set; }
    public bool IncludePageFacts { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AiUsageLogRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid? RecommendationId { get; set; }
    public Guid? CrawlPageId { get; set; }
    public string? PageUrl { get; set; }
    public string GenerationType { get; set; } = string.Empty;
    public int Credits { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? Model { get; set; }
    public string? ResponseJson { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>GAP-31: one idempotent recommendation write (claimed before the work, completed with the response that a retry replays).</summary>
public sealed class RecommendationRequestRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public byte[] RequestHash { get; set; } = Array.Empty<byte>();
    public Guid? RecommendationId { get; set; }
    public string? ResponseJson { get; set; }
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class AiUsageByTypeRow
{
    public string GenerationType { get; set; } = string.Empty;
    public long Credits { get; set; }
    public long Count { get; set; }
}
