using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>A page of rows plus the total match count.</summary>
public sealed record RowPage<T>(IReadOnlyList<T> Items, long Total);

/// <summary>DG-ON-013 read side (history, detail, comparison storage, lifecycle). Every statement filters organization_id.</summary>
public interface IAuditHistoryRepository
{
    Task<RowPage<SnapshotRow>> ListSnapshotsAsync(Guid organizationId, Guid websiteId, AuditHistoryFilter filter, CancellationToken ct = default);
    Task<SnapshotRow?> GetSnapshotAsync(Guid organizationId, Guid snapshotId, CancellationToken ct = default);
    Task<RowPage<SnapshotIssueRow>> ListSnapshotIssuesAsync(Guid organizationId, Guid snapshotId, SnapshotIssueFilter filter, CancellationToken ct = default);
    Task<IReadOnlyList<SnapshotIssueRow>> GetAllSnapshotIssuesAsync(Guid organizationId, Guid snapshotId, CancellationToken ct = default);
    Task<RowPage<SnapshotPageRow>> ListSnapshotPagesAsync(Guid organizationId, Guid snapshotId, int page, int pageSize, string? search, CancellationToken ct = default);
    Task<IReadOnlyList<SnapshotPageRow>> GetAllSnapshotPagesAsync(Guid organizationId, Guid snapshotId, CancellationToken ct = default);
    Task<RowPage<SnapshotRecommendationRow>> ListSnapshotRecommendationsAsync(Guid organizationId, Guid snapshotId, int page, int pageSize, CancellationToken ct = default);
    Task<IReadOnlyList<LifecycleEventRow>> ListEventsForJobAsync(Guid organizationId, Guid crawlJobId, int limit, CancellationToken ct = default);

    /// <summary>Fingerprints present in <paramref name="toSnapshotId"/>, absent from <paramref name="fromSnapshotId"/> and seen in a snapshot older than "from".</summary>
    Task<IReadOnlyList<string>> GetPreviouslySeenFingerprintsAsync(Guid organizationId, Guid websiteId, Guid fromSnapshotId, Guid toSnapshotId, DateTimeOffset fromCreatedAt, CancellationToken ct = default);
    Task<ComparisonRow?> GetComparisonByPairAsync(Guid organizationId, Guid fromSnapshotId, Guid toSnapshotId, CancellationToken ct = default);
    /// <summary>Inserts the comparison, or returns the one already stored for the pair (no duplicates).</summary>
    Task<ComparisonRow> SaveComparisonAsync(Guid organizationId, Guid? userId, AuditComparisonResult result, decimal? scoreDelta, string resultJson, CancellationToken ct = default);
    Task<RowPage<ComparisonRow>> ListComparisonsAsync(Guid organizationId, Guid websiteId, int page, int pageSize, CancellationToken ct = default);
    Task<ComparisonRow?> GetComparisonAsync(Guid organizationId, Guid comparisonId, CancellationToken ct = default);

    Task<RowPage<LifecycleStateRow>> ListLifecycleAsync(Guid organizationId, Guid websiteId, LifecycleFilter filter, CancellationToken ct = default);
    Task<LifecycleStateRow?> GetStateByFindingAsync(Guid organizationId, Guid findingId, CancellationToken ct = default);
    Task<IReadOnlyList<LifecycleEventRow>> ListEventsForIssueAsync(Guid organizationId, Guid websiteId, string fingerprint, CancellationToken ct = default);

    Task<AuditRunStatsRow> GetAuditRunStatsAsync(Guid organizationId, Guid websiteId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
    Task<LifecycleCountsRow> GetLifecycleCountsAsync(Guid organizationId, Guid websiteId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
    Task<IReadOnlyList<TrendRow>> GetTrendAsync(Guid organizationId, Guid websiteId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
    Task<IReadOnlyList<DistributionRow>> GetLifecycleDistributionAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<SnapshotRow?> GetLatestSnapshotAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
}
