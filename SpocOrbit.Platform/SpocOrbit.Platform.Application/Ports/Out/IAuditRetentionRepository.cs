using SpocOrbit.Platform.Application.Models.AuditRetention;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-013 F2: retention policy storage, cleanup run bookkeeping and the cleanup operations themselves. Every statement filters
/// organization_id. <c>websiteId == null</c> means "the organization-wide policy": it covers every website without its own policy.
/// </summary>
public interface IAuditRetentionRepository
{
    Task<RetentionPolicyRow?> GetPolicyAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);

    /// <summary>Upserts the policy and appends the change to the append-only policy log in one transaction.</summary>
    Task<RetentionPolicyRow> SavePolicyAsync(Guid organizationId, Guid? websiteId, RetentionPolicyValues values, Guid userId,
        DateTimeOffset now, string? previousJson, string newJson, CancellationToken ct = default);

    Task<IReadOnlyList<RetentionPolicyRow>> ListEnabledPoliciesAsync(int limit, CancellationToken ct = default);

    /// <summary>Claims a run for (organization, key): inserts it, or re-opens a Failed (attempts left) / stale Running one. Null = nothing to do.</summary>
    Task<Guid?> TryBeginRunAsync(Guid organizationId, Guid? websiteId, string idempotencyKey, DateTimeOffset now, int maxAttempts,
        DateTimeOffset staleBefore, CancellationToken ct = default);
    Task CompleteRunAsync(Guid runId, int pagesPurged, int comparisonsDeleted, int snapshotsArchived, DateTimeOffset now, CancellationToken ct = default);
    Task FailRunAsync(Guid runId, string error, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Deletes page-level data (crawl pages and everything that depends on them) of old, finished audits. Returns pages removed.</summary>
    Task<int> PurgePageDataAsync(Guid organizationId, Guid? websiteId, DateTimeOffset cutoff, int batchSize, CancellationToken ct = default);
    Task<int> DeleteExpiredComparisonsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset cutoff, int batchSize, CancellationToken ct = default);
    /// <summary>Marks old snapshots as archived (side table; the immutable snapshot is untouched). Returns snapshots archived.</summary>
    Task<int> ArchiveSnapshotsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset snapshotCutoff, DateTimeOffset comparisonCutoff,
        Guid? runId, DateTimeOffset now, int batchSize, CancellationToken ct = default);

    Task<EligibleCountsRow> CountEligibleAsync(Guid organizationId, Guid? websiteId, CleanupCutoffs cutoffs, CancellationToken ct = default);
    Task<CleanupRunRow?> GetLastRunAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);
    Task<RowPage<CleanupRunRow>> ListRunsAsync(Guid organizationId, int page, int pageSize, CancellationToken ct = default);
}
