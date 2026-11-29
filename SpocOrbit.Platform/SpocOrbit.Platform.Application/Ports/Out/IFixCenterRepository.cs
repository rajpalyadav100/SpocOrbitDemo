using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Fixes;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-FIX-001 persistence: template-catalogue recommendations (cache), fingerprint-keyed review marks, the
/// append-only audit, and the Fix Center aggregates. Every query filters by organization_id.</summary>
public interface IFixCenterRepository
{
    // ---- Recommendations (cache key: website + fingerprint + template key/version + evidence hash) ----

    Task<FixRecommendationRow?> GetByKeyAsync(Guid organizationId, Guid websiteId, string fingerprint, string templateKey,
        int templateVersion, string evidenceHash, CancellationToken ct = default);

    /// <summary>Stores a recommendation unless one with the same cache key already exists; returns the stored row.</summary>
    Task<FixRecommendationRow> AddRecommendationAsync(Guid organizationId, NewFixRecommendation recommendation,
        CancellationToken ct = default);

    // ---- Review marks (one active mark per website + fingerprint) ----

    Task<ReviewMarkRow?> GetActiveMarkAsync(Guid organizationId, Guid websiteId, string fingerprint, CancellationToken ct = default);

    Task<ReviewMarkRow?> GetMarkByIdAsync(Guid organizationId, Guid markId, CancellationToken ct = default);

    /// <summary>Creates the active mark when none exists and returns the active mark either way.</summary>
    Task<ReviewMarkRow> AddMarkAsync(Guid organizationId, Guid websiteId, string fingerprint, string ruleCode, string? note,
        Guid? assigneeUserId, Guid markedByUserId, CancellationToken ct = default);

    /// <summary>Rows affected: 0 when the stored version no longer equals <paramref name="expectedVersion"/>.</summary>
    Task<int> UpdateMarkAsync(Guid organizationId, Guid markId, byte[] expectedVersion, string? note, Guid? assigneeUserId,
        CancellationToken ct = default);

    Task<int> ClearMarkAsync(Guid organizationId, Guid markId, byte[] expectedVersion, Guid clearedByUserId,
        CancellationToken ct = default);

    Task<(IReadOnlyList<ReviewMarkListRow> Items, long TotalCount)> ListMarksAsync(Guid organizationId, Guid? websiteId,
        Guid? assigneeUserId, string? state, PageRequest page, CancellationToken ct = default);

    // ---- Append-only audit ----

    /// <summary>Appends an event. Returns false when a client-reported event with the same dedupe key already exists.</summary>
    Task<bool> AddAuditEventAsync(NewFixAuditEvent auditEvent, CancellationToken ct = default);

    Task<(IReadOnlyList<FixAuditEventRow> Items, long TotalCount)> ListAuditEventsAsync(Guid organizationId, Guid websiteId,
        string fingerprint, PageRequest page, CancellationToken ct = default);

    // ---- Fix Center aggregates over current problems ----

    Task<IReadOnlyList<FixGroupRow>> ListGroupsAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);

    Task<(IReadOnlyList<FixGroupProblemRow> Items, long TotalCount)> ListGroupProblemsAsync(Guid organizationId, string ruleCode,
        Guid? websiteId, PageRequest page, CancellationToken ct = default);

    Task<FixMarkCountsRow> GetMarkCountsAsync(Guid organizationId, Guid? websiteId, Guid userId, CancellationToken ct = default);
}
