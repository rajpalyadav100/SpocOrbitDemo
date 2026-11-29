using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

public interface IFixService
{
    /// <summary>Returns the suggested fix for this problem, generating (and storing) it the first time or when the template
    /// version or the evidence changed. Deterministic and offline: no page fetch, no AI. Tenant-scoped: throws
    /// NotFoundException if the finding doesn't belong to the caller's organization.</summary>
    Task<FixRecommendationDto> GetOrGenerateAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId,
        CancellationToken ct = default);

    /// <summary>Legacy (v1) action endpoint: records Copied / MarkedForReview / Dismissed / Viewed against a fix and, for
    /// MarkedForReview/Dismissed, updates the fix's v1 review status. New clients use the review-mark and copy-event APIs.</summary>
    Task<FixRecommendationDto> RecordActionAsync(Guid organizationId, Guid? userId, Guid fixId,
        FixAuditAction action, string? metadata, CancellationToken ct = default);
}
