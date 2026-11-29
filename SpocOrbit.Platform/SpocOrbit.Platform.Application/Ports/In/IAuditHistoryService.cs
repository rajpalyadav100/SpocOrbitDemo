using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-013 F1.2-F1.8: audit history, snapshot detail, comparison, issue lifecycle and monitoring overview. Tenant and website scoped.
/// GAP-18: also the owner of the unified issue status (<see cref="IIssueStatusService"/>).</summary>
public interface IAuditHistoryService : IIssueStatusService
{
    Task<AuditMonitoringOverviewDto> GetOverviewAsync(Guid organizationId, Guid websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default);
    Task<PagedResult<AuditHistoryItemDto>> ListHistoryAsync(Guid organizationId, Guid websiteId, AuditHistoryFilter filter, CancellationToken ct = default);
    Task<AuditSnapshotDetailDto> GetSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct = default);
    Task<PagedResult<SnapshotIssueDto>> ListSnapshotIssuesAsync(Guid organizationId, Guid websiteId, Guid snapshotId, SnapshotIssueFilter filter, CancellationToken ct = default);
    Task<PagedResult<SnapshotPageDto>> ListSnapshotPagesAsync(Guid organizationId, Guid websiteId, Guid snapshotId, int page, int pageSize, string? search, CancellationToken ct = default);
    Task<PagedResult<SnapshotRecommendationDto>> ListSnapshotRecommendationsAsync(Guid organizationId, Guid websiteId, Guid snapshotId, int page, int pageSize, CancellationToken ct = default);

    /// <summary>Compares two snapshots of the same website; a repeat request for the same pair returns the stored comparison.</summary>
    Task<AuditComparisonDto> CompareAsync(Guid organizationId, Guid userId, Guid websiteId, Guid fromSnapshotId, Guid toSnapshotId, CancellationToken ct = default);
    Task<PagedResult<AuditComparisonListItemDto>> ListComparisonsAsync(Guid organizationId, Guid websiteId, int page, int pageSize, CancellationToken ct = default);
    Task<AuditComparisonDto> GetComparisonAsync(Guid organizationId, Guid websiteId, Guid comparisonId, string? classification, CancellationToken ct = default);

    Task<PagedResult<IssueLifecycleItemDto>> ListLifecycleAsync(Guid organizationId, Guid websiteId, LifecycleFilter filter, CancellationToken ct = default);

    /// <summary>Design gap 6: the audit history list as CSV, with the list's filters and sort (at most <see cref="AuditHistoryRules.MaxExportRows"/> rows).</summary>
    Task<AuditHistoryExportDto> ExportHistoryAsync(Guid organizationId, Guid websiteId, AuditHistoryFilter filter, CancellationToken ct = default);

    /// <summary>Design gap 6: download of one snapshot: its stored issues as CSV (404 for another tenant's or website's snapshot).</summary>
    Task<AuditHistoryExportDto> ExportSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct = default);
    Task<IReadOnlyList<IssueLifecycleEventDto>> GetIssueHistoryAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default);

    /// <summary>Sets the user's review decision (GAP-18: the unified issue status; legacy None = Open). The automatic lifecycle classification is untouched;
    /// the change is recorded with the actor and mirrored to the finding.</summary>
    Task<IssueLifecycleItemDto> UpdateReviewStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid findingId, string reviewStatus, CancellationToken ct = default);
}
