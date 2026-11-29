namespace SpocOrbit.Platform.Application.Models.Cms;

// ---------------- connections ----------------

/// <summary>BE-ON-015: a supported CMS provider and what it can do. Unavailable providers are listed so the UI can show "coming soon".</summary>
public sealed record CmsProviderDto(string Code, string Name, bool Available, IReadOnlyList<string> SupportedFields, bool SupportsRollback);

/// <summary>BE-ON-015: connection metadata. The credential reference and secret are never part of a response.</summary>
public sealed record CmsConnectionDto(
    Guid Id, Guid WebsiteId, string Provider, string Name, string SiteIdentifier, string Status, bool Enabled,
    DateTimeOffset? LastTestedAt, DateTimeOffset? LastSuccessfulAt, string? LastTestMessage, Guid CreatedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record CreateCmsConnectionInput(Guid WebsiteId, string Provider, string Name, string SiteIdentifier, string CredentialRef);

public sealed record UpdateCmsConnectionInput(Guid ConnectionId, string Name, string SiteIdentifier);

public sealed class CmsConnectionRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string SiteIdentifier { get; set; } = string.Empty;
    public string CredentialRef { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset? LastTestedAt { get; set; }
    public DateTimeOffset? LastSuccessfulAt { get; set; }
    public string? LastTestMessage { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

// ---------------- changes ----------------

public sealed record CmsPreviewItemInput(Guid RecommendationId, string? ResourceId);

public sealed record CmsPreviewInput(Guid WebsiteId, Guid ConnectionId, IReadOnlyList<CmsPreviewItemInput> Items);

/// <summary>One approved change. <see cref="PreviewVersion"/> is the change hash returned by the preview; the server rejects the approval when it no longer matches.</summary>
public sealed record CmsApprovalItemInput(Guid ChangeId, string PreviewVersion);

public sealed record CmsApproveInput(Guid WebsiteId, IReadOnlyList<CmsApprovalItemInput> Items, bool Confirmed);

/// <summary>Apply accepts only an approval reference and change ids. It never carries values.</summary>
public sealed record CmsApplyInput(Guid WebsiteId, Guid ApprovalId, IReadOnlyList<Guid> ChangeIds, string? IdempotencyKey);

public sealed record CmsValidateInput(Guid WebsiteId, IReadOnlyList<Guid> ChangeIds);

public sealed record CmsRollbackInput(Guid WebsiteId, Guid ChangeId, bool Confirmed);

public sealed record CmsChangeFilter(Guid WebsiteId, string? Status, int Page, int PageSize);

public sealed record CmsDiffSegment(string Kind, string Text);

public sealed record CmsDiffDto(bool Changed, int BeforeLength, int AfterLength, IReadOnlyList<CmsDiffSegment> Segments);

public sealed record CmsChangeDto(
    Guid Id, Guid WebsiteId, Guid ConnectionId, Guid RecommendationId, string Provider, string PageUrl, string ResourceId, string ChangeType,
    string BeforeValue, string ProposedValue, string? ApprovedValue, string PreviewVersion, CmsDiffDto Difference, string Status, string ConflictStatus,
    string ValidationStatus, IReadOnlyList<string> ValidationErrors, DateTimeOffset? PreviewExpiresAt, bool PreviewStale, Guid? ApprovalId,
    Guid RequestedBy, Guid? ApprovedBy, DateTimeOffset? ApprovedAt, DateTimeOffset? AppliedAt, string? CmsResponse, string? ErrorDetails,
    bool RetryAvailable, bool RollbackAvailable, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record CmsPreviewSkippedDto(Guid RecommendationId, string Reason);

public sealed record CmsPreviewResultDto(IReadOnlyList<CmsChangeDto> Changes, IReadOnlyList<CmsPreviewSkippedDto> Skipped);

public sealed record CmsValidationItemDto(Guid ChangeId, bool Valid, IReadOnlyList<string> Errors);

public sealed record CmsApprovalDto(Guid ApprovalId, IReadOnlyList<CmsChangeDto> Changes);

public sealed record CmsApplyResultDto(Guid ApprovalId, IReadOnlyList<CmsChangeDto> Changes);

public sealed record CmsBatchProgressDto(Guid? ApprovalId, int Total, int Applied, int Failed, int Conflict, int InProgress, string BatchStatus);

public sealed record CmsChangeStatusDto(
    Guid ChangeId, Guid RecommendationId, string PageUrl, string ChangeType, string Status, string? CmsResponse, DateTimeOffset? AppliedAt,
    string? ErrorDetails, bool RetryAvailable, bool RollbackAvailable, CmsBatchProgressDto Batch);

public sealed record CmsEligibleRecommendationDto(Guid Id, string PageUrl, string Title, string Priority, IReadOnlyList<string> ChangeTypes);

public sealed record CmsAuditEntryDto(
    Guid Id, Guid WebsiteId, Guid? ConnectionId, Guid? ChangeId, Guid? RecommendationId, string Action, string? BeforeValue, string? AfterValue,
    Guid? UserId, string Result, string? CmsResponse, DateTimeOffset OccurredAt);

// ---------------- persistence rows ----------------

/// <summary>One CMS change application (one field of one page). Batches share <see cref="ApprovalId"/>.</summary>
public sealed class CmsChangeRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid RecommendationId { get; set; }
    public Guid ConnectionId { get; set; }
    public Guid? ApprovalId { get; set; }
    public string ResourceId { get; set; } = string.Empty;
    public string PageUrl { get; set; } = string.Empty;
    public string ChangeType { get; set; } = string.Empty;
    public string BeforeValue { get; set; } = string.Empty;
    public string ProposedValue { get; set; } = string.Empty;
    public string? ApprovedValue { get; set; }
    public string ChangeHash { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid RequestedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset? PreviewExpiresAt { get; set; }
    public DateTimeOffset? AppliedAt { get; set; }
    public string? CmsResponse { get; set; }
    public string? FailureDetails { get; set; }
    public string? ErrorKind { get; set; }
    public string? IdempotencyKey { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset? LeaseExpiresAt { get; set; }
    public DateTimeOffset? RollbackRequestedAt { get; set; }
    public Guid? RollbackRequestedBy { get; set; }
    public string? RollbackCurrentValue { get; set; }
    public string? RollbackResponse { get; set; }
    public DateTimeOffset? RolledBackAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed record NewCmsAudit(
    Guid OrganizationId, Guid WebsiteId, Guid? ConnectionId, Guid? ChangeId, Guid? RecommendationId, string Action, string? BeforeValue, string? AfterValue,
    Guid? UserId, string Result, string? CmsResponse, DateTimeOffset OccurredAt);
