using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditRetention;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-013 F2.6-F2.8: audit retention policy, cleanup execution and cleanup monitoring.</summary>
public interface IAuditRetentionService
{
    /// <summary>Effective policy: website override, else organization policy, else the plan default (auto cleanup off).</summary>
    Task<AuditRetentionPolicyDto> GetPolicyAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);
    Task<AuditRetentionPolicyDto> UpdatePolicyAsync(Guid organizationId, Guid userId, Guid? websiteId, AuditRetentionInput input, CancellationToken ct = default);
    Task<AuditCleanupStatusDto> GetCleanupStatusAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);
    Task<PagedResult<CleanupRunDto>> ListCleanupHistoryAsync(Guid organizationId, int page, int pageSize, CancellationToken ct = default);

    /// <summary>Worker entry: runs the cleanup of every policy with auto cleanup enabled. Idempotent per policy and day; returns runs executed.</summary>
    Task<int> RunCleanupAsync(CancellationToken ct = default);
}
