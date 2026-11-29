using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Fixes;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Models.Fixes;

// ---- Persistence rows (Dapper) ----

public sealed class FixRecommendationRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public string Source { get; set; } = string.Empty; // "Seo" | "Accessibility"
    public Guid FindingId { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public int FixKind { get; set; }
    public int Confidence { get; set; }
    public bool RequiresManualReview { get; set; }
    public string Guidance { get; set; } = string.Empty;
    public string? CodeBefore { get; set; }
    public string? CodeAfter { get; set; }
    public string GeneratedBy { get; set; } = string.Empty;
    public int Status { get; set; }
    public DateTimeOffset GeneratedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // ---- BE-FIX-001 (null on rows generated before the template catalogue existed) ----
    public string? Fingerprint { get; set; }
    public string? Category { get; set; }
    public string TemplateKey { get; set; } = "legacy";
    public int TemplateVersion { get; set; }
    public string EvidenceHash { get; set; } = string.Empty;
    public string? FixType { get; set; }
    public int? ConfidenceScore { get; set; }
    public string? ConfidenceBand { get; set; }
    public string? ConfidenceFactors { get; set; }
    public string? ReviewRequirement { get; set; }
    public string? ReviewReasons { get; set; }
    public string? Impact { get; set; }
    public string? Steps { get; set; }
    public string? CodeExamples { get; set; }
    public string? BeforeAfterMetadata { get; set; }
    public string? ReferencesJson { get; set; }
    public string? OtherElements { get; set; }
}

/// <summary>What the service hands the repository to store (JSON columns already serialized).</summary>
public sealed record NewFixRecommendation(
    Guid WebsiteId, string Source, Guid FindingId, string Fingerprint, string Category, string RuleCode,
    string TemplateKey, int TemplateVersion, string EvidenceHash, string FixType, int ConfidenceScore, string ConfidenceBand,
    string ConfidenceFactorsJson, string ReviewRequirement, string ReviewReasonsJson, string Impact, string StepsJson,
    string CodeExamplesJson, string BeforeAfterMetadataJson, string ReferencesJson, string OtherElementsJson,
    int LegacyFixKind, int LegacyConfidence, bool RequiresManualReview, string Guidance, string? CodeBefore, string? CodeAfter);

public sealed class ReviewMarkRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public string Fingerprint { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string? Note { get; set; }
    public Guid? AssigneeUserId { get; set; }
    public string? AssigneeName { get; set; }
    public Guid MarkedByUserId { get; set; }
    public string? MarkedByName { get; set; }
    public DateTimeOffset MarkedAt { get; set; }
    public Guid? ClearedByUserId { get; set; }
    public string? ClearedByName { get; set; }
    public DateTimeOffset? ClearedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public sealed class ReviewMarkListRow
{
    public Guid MarkId { get; set; }
    public Guid FindingId { get; set; }
    public string Source { get; set; } = string.Empty;
    public Guid WebsiteId { get; set; }
    public string WebsiteName { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
    public string? Url { get; set; }
    public int Severity { get; set; }
    public string State { get; set; } = string.Empty;
    public string? Note { get; set; }
    public Guid MarkedByUserId { get; set; }
    public string? MarkedByName { get; set; }
    public Guid? AssigneeUserId { get; set; }
    public string? AssigneeName { get; set; }
    public DateTimeOffset MarkedAt { get; set; }
}

public sealed class FixAuditEventRow
{
    public Guid Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid? ActorUserId { get; set; }
    public string? ActorName { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

public sealed record NewFixAuditEvent(
    Guid OrganizationId, Guid WebsiteId, string Fingerprint, Guid FindingId, Guid? RecommendationId, string Action,
    Guid? ActorUserId, string? DetailsJson, string? CorrelationId, string? DedupeKey);

public sealed class FixGroupRow
{
    public string RuleCode { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public int HighestSeverity { get; set; }
    public int ProblemCount { get; set; }
    public int AffectedElements { get; set; }
    public int WebsiteCount { get; set; }
    public int MarkedForReviewCount { get; set; }
}

public sealed class FixGroupProblemRow
{
    public Guid FindingId { get; set; }
    public string Source { get; set; } = string.Empty;
    public Guid WebsiteId { get; set; }
    public string WebsiteName { get; set; } = string.Empty;
    public string? Url { get; set; }
    public int Severity { get; set; }
    public string? ChangeStatus { get; set; }
    public int Occurrences { get; set; }
    public bool MarkedForReview { get; set; }
}

public sealed class FixMarkCountsRow
{
    public int MarkedForReview { get; set; }
    public int AssignedToMe { get; set; }
}

// ---- API DTOs ----

public sealed record UserRefDto(Guid UserId, string DisplayName);

public sealed record ReviewMarkDto(
    Guid MarkId, string State, string? Note, UserRefDto MarkedBy, DateTimeOffset MarkedAt, UserRefDto? Assignee,
    UserRefDto? ClearedBy, DateTimeOffset? ClearedAt, bool CallerCanClear, string ETag);

public sealed record FixProblemSectionDto(string Title, string Severity, string ChangeStatus, string WebsiteName, string? Url, string Description);

public sealed record FixEvidenceRefDto(string Type, int ElementCount, string Summary);

/// <summary>The fix for one problem. The first block is the DG-FIX-001 v1 contract (unchanged, so existing clients keep
/// working); everything after <c>UpdatedAt</c> is BE-FIX-001 and optional for them.</summary>
public sealed record FixRecommendationDto(
    Guid Id,
    Guid WebsiteId,
    string Source,
    Guid FindingId,
    string RuleCode,
    string FixKind,
    string Confidence,
    bool RequiresManualReview,
    string Guidance,
    string? CodeBefore,
    string? CodeAfter,
    string GeneratedBy,
    string Status,
    DateTimeOffset GeneratedAt,
    DateTimeOffset UpdatedAt,
    // ---- BE-FIX-001 ----
    string? TemplateKey = null,
    int? TemplateVersion = null,
    string? FixType = null,
    int? ConfidenceScore = null,
    string? ConfidenceBand = null,
    IReadOnlyList<ConfidenceFactorDto>? ConfidenceFactors = null,
    string? ReviewRequirement = null,
    IReadOnlyList<ReviewReasonDto>? ReviewReasons = null,
    string? Presentation = null,
    string? ReviewWarning = null,
    FixProblemSectionDto? Problem = null,
    string? Impact = null,
    FixEvidenceRefDto? Evidence = null,
    IReadOnlyList<string>? Steps = null,
    IReadOnlyList<CodeExampleDto>? CodeExamples = null,
    IReadOnlyDictionary<string, object?>? BeforeAfterMetadata = null,
    IReadOnlyList<ReferenceDto>? References = null,
    int OtherElementsCount = 0,
    IReadOnlyList<string>? OtherElementSelectors = null,
    ReviewMarkDto? ReviewMark = null,
    bool IsCurrent = true,
    string? Disclaimer = null);

public sealed record FixCenterSummaryDto(
    int ProblemsWithFixes,
    int FixGroups,
    IReadOnlyDictionary<string, int> ByConfidenceBand,
    IReadOnlyDictionary<string, int> ByFixType,
    IReadOnlyDictionary<string, int> ByCategory,
    int ManualReviewRequired,
    int MarkedForReview,
    int AssignedToMe);

public sealed record FixGroupListItemDto(
    string RuleCode, string RuleTitle, string Category, string TemplateKey, string FixType, string BaseConfidenceBand,
    string DefaultReviewRequirement, string HighestSeverity, int ProblemCount, int AffectedElements, int WebsiteCount,
    int MarkedForReviewCount, string ImpactSummary);

public sealed record FixGroupProblemDto(
    Guid FindingId, string Source, Guid WebsiteId, string WebsiteName, string? Url, string Severity, string ChangeStatus,
    int Occurrences, bool MarkedForReview);

public sealed record FixGroupDetailDto(
    string RuleCode, string RuleTitle, string Category, string TemplateKey, int TemplateVersion, string FixType,
    string BaseConfidenceBand, string DefaultReviewRequirement, string Impact, IReadOnlyList<string> Steps,
    IReadOnlyList<CodeExampleDto> GenericExamples, IReadOnlyList<ReferenceDto> References,
    PagedResult<FixGroupProblemDto> Problems);

public sealed record ReviewMarkListItemDto(
    Guid MarkId, Guid FindingId, string Source, Guid WebsiteId, string WebsiteName, string RuleCode, string RuleTitle,
    string? Url, string Severity, string State, string? NotePreview, UserRefDto MarkedBy, UserRefDto? Assignee,
    DateTimeOffset MarkedAt);

public sealed record FixActivityDto(Guid EventId, string Action, UserRefDto? Actor, DateTimeOffset OccurredAt, string Text);

public sealed record ReviewMarkResult(ReviewMarkDto Mark, bool Created);

/// <summary>Fix group list filters (all optional). Multi-value filters are comma-separated.</summary>
public sealed record FixGroupFilter(
    Guid? WebsiteId, string? Category, string? Confidence, string? FixType, string? Review, string? Query, string? Sort);
