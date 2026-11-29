using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-ON-015: CMS connection metadata (never secrets). Every statement filters <c>organization_id</c>.</summary>
public interface ICmsConnectionRepository
{
    /// <summary>Inserts a connection. False when the name is already used for the website (unique index).</summary>
    Task<bool> TryInsertAsync(CmsConnectionRow row, CancellationToken ct = default);

    Task<CmsConnectionRow?> GetAsync(Guid organizationId, Guid connectionId, CancellationToken ct = default);

    Task<IReadOnlyList<CmsConnectionRow>> ListAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);

    /// <summary>Updates name and site identifier and resets the status to Pending. False when the name is taken for the website.</summary>
    Task<bool> TryUpdateMetadataAsync(Guid organizationId, Guid connectionId, string name, string siteIdentifier, DateTimeOffset now, CancellationToken ct = default);

    Task SetTestResultAsync(Guid organizationId, Guid connectionId, string status, string? message, bool success, DateTimeOffset now, CancellationToken ct = default);

    Task SetStatusAsync(Guid organizationId, Guid connectionId, string status, DateTimeOffset now, CancellationToken ct = default);
}

/// <summary>BE-ON-015: CMS change applications. Every statement filters <c>organization_id</c>; transitions are compare-and-set on the current status.</summary>
public interface ICmsChangeRepository
{
    Task<CmsChangeRow?> GetAsync(Guid organizationId, Guid changeId, CancellationToken ct = default);

    /// <summary>The not-yet-finished change for the recommendation, field and connection, if any (so a preview refreshes it instead of duplicating it).</summary>
    Task<CmsChangeRow?> FindOpenAsync(Guid organizationId, Guid recommendationId, string changeType, Guid connectionId, CancellationToken ct = default);

    /// <summary>Inserts a preview row. False when an open change for the same recommendation/field/connection already exists (unique index).</summary>
    Task<bool> TryInsertAsync(CmsChangeRow row, CancellationToken ct = default);

    /// <summary>Replaces the preview (before/proposed/hash/expiry), clears any approval and sets PendingApproval. Only from a not-yet-queued status.</summary>
    Task<bool> RefreshPreviewAsync(CmsChangeRow row, CancellationToken ct = default);

    /// <summary>PendingApproval to Approved for the exact hash. False when the row moved on or the hash differs.</summary>
    Task<bool> TryApproveAsync(Guid organizationId, Guid changeId, string expectedHash, Guid approvalId, string approvedValue, Guid approvedBy, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Approved to Queued for the approval reference. False when another request already queued it (duplicate publish guard).</summary>
    Task<bool> TryQueueAsync(Guid organizationId, Guid changeId, Guid approvalId, string? idempotencyKey, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Failed to Queued so the user can retry; the approval stays and is re-verified against the CMS by the worker.</summary>
    Task<bool> TryRequeueFailedAsync(Guid organizationId, Guid changeId, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Atomically claims the next Queued change (or an expired Processing lease with attempts left), UPDLOCK/READPAST.</summary>
    Task<CmsChangeRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default);

    /// <summary>Compare-and-set finish of a claimed change (Applied/Failed/ConflictDetected, or Queued for a retry).</summary>
    Task<bool> CompleteAsync(Guid changeId, string fromStatus, string toStatus, DateTimeOffset? appliedAt, string? cmsResponse, string? failure, string? errorKind, bool clearApproval, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Marks an unfinished preview as ConflictDetected (approval invalidated).</summary>
    Task<bool> MarkConflictAsync(Guid organizationId, Guid changeId, string fromStatus, string? failure, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Applied to RollbackPending. False when it is no longer Applied (duplicate rollback guard).</summary>
    Task<bool> TryBeginRollbackAsync(Guid organizationId, Guid changeId, Guid requestedBy, string currentValue, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Finishes a rollback: RolledBack, RollbackFailed, or back to Applied when it was blocked by a conflict.</summary>
    Task<bool> FinishRollbackAsync(Guid organizationId, Guid changeId, string toStatus, string? response, DateTimeOffset now, CancellationToken ct = default);

    Task<(IReadOnlyList<CmsChangeRow> Items, long Total)> ListAsync(Guid organizationId, CmsChangeFilter filter, CancellationToken ct = default);

    Task<IReadOnlyList<CmsChangeRow>> ListByApprovalAsync(Guid organizationId, Guid approvalId, CancellationToken ct = default);

    Task<IReadOnlyList<CmsChangeRow>> ListByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default);

    /// <summary>Changes of the recommendation that are neither Applied nor finished unsuccessfully (so the recommendation can be completed once none remain).</summary>
    Task<int> CountUnfinishedForRecommendationAsync(Guid organizationId, Guid recommendationId, CancellationToken ct = default);
}

/// <summary>BE-ON-015: append-only CMS audit trail. There is deliberately no update or delete method.</summary>
public interface ICmsAuditRepository
{
    Task AddAsync(NewCmsAudit entry, CancellationToken ct = default);

    Task<(IReadOnlyList<CmsAuditEntryDto> Items, long Total)> ListAsync(Guid organizationId, Guid websiteId, Guid? changeId, string? action, int page, int pageSize, CancellationToken ct = default);
}
