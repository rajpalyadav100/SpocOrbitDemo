using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-FIX-001 v1 access to stored recommendations (used by the verification flow and the legacy action endpoint).</summary>
public interface IFixRepository
{
    /// <summary>The latest stored recommendation for this finding, if any.</summary>
    Task<FixRecommendationRow?> GetAsync(Guid organizationId, Guid websiteId, string source, Guid findingId,
        CancellationToken ct = default);

    /// <summary>Looked up by fix id alone (route shape is /fixes/{fixId}/actions) — still filters by
    /// organization_id in the query itself, so cross-tenant lookups return null, not another tenant's row.</summary>
    Task<FixRecommendationRow?> GetByIdAsync(Guid organizationId, Guid fixId, CancellationToken ct = default);

    Task<FixRecommendationRow?> UpdateStatusAsync(Guid organizationId, Guid fixId, FixReviewStatus status,
        CancellationToken ct = default);

    /// <summary>Legacy (v1) audit of fix actions. New fix actions are written to the append-only fix audit events.</summary>
    Task RecordAuditAsync(Guid organizationId, Guid? userId, Guid fixId, FixAuditAction action,
        string? metadata, CancellationToken ct = default);
}
