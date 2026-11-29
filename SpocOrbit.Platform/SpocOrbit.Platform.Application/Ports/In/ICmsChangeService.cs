using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Cms;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// BE-ON-015: CMS change application workflow: eligibility, exact before/after preview with conflict detection, validation, hash-bound approval,
/// queued publishing, status, audit and rollback. Nothing is published automatically: apply accepts only an approval reference, and the worker
/// re-reads the CMS and refuses to overwrite a value that changed after the preview.
/// </summary>
public interface ICmsChangeService
{
    Task<IReadOnlyList<CmsEligibleRecommendationDto>> ListEligibleRecommendationsAsync(Guid organizationId, Guid websiteId, Guid connectionId, CancellationToken ct = default);

    Task<CmsPreviewResultDto> PreviewAsync(Guid organizationId, Guid userId, CmsPreviewInput input, CancellationToken ct = default);

    Task<CmsChangeDto> GetAsync(Guid organizationId, Guid websiteId, Guid changeId, CancellationToken ct = default);

    Task<IReadOnlyList<CmsValidationItemDto>> ValidateAsync(Guid organizationId, CmsValidateInput input, CancellationToken ct = default);

    Task<CmsApprovalDto> ApproveAsync(Guid organizationId, Guid userId, CmsApproveInput input, CancellationToken ct = default);

    Task<CmsApplyResultDto> ApplyAsync(Guid organizationId, Guid userId, CmsApplyInput input, CancellationToken ct = default);

    Task<PagedResult<CmsChangeDto>> ListAsync(Guid organizationId, CmsChangeFilter filter, CancellationToken ct = default);

    Task<CmsChangeStatusDto> GetStatusAsync(Guid organizationId, Guid websiteId, Guid changeId, CancellationToken ct = default);

    Task<PagedResult<CmsAuditEntryDto>> ListAuditAsync(Guid organizationId, Guid websiteId, Guid? changeId, string? action, int page, int pageSize, CancellationToken ct = default);

    Task<CmsChangeDto> RollbackAsync(Guid organizationId, Guid userId, CmsRollbackInput input, CancellationToken ct = default);

    /// <summary>Worker entry point: claims and publishes queued changes. Never throws for a single change; returns how many were processed.</summary>
    Task<int> ProcessPendingAsync(TimeSpan lease, int batchSize, CancellationToken ct = default);
}
