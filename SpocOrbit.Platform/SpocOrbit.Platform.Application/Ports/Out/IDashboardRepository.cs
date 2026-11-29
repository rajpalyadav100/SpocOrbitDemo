using SpocOrbit.Platform.Application.Models.Dashboard;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-DASH-001: read-only aggregates for the main dashboard over existing tables (websites, crawl_jobs, crawl_schedules,
/// seo_findings, a11y_findings, seo_audit_snapshots, comparisons and the fix/CMS activity tables). Every method filters
/// <c>organization_id</c>; a null <c>websiteId</c> means the whole organization. No table is owned by the dashboard.</summary>
public interface IDashboardRepository
{
    /// <summary>Active (not paused, not archived) websites.</summary>
    Task<int> CountMonitoredWebsitesAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);

    /// <summary>Completed crawl jobs whose completion falls in [startUtc, endUtc).</summary>
    Task<int> CountCompletedScansAsync(Guid organizationId, Guid? websiteId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken ct = default);

    /// <summary>True when a crawl is pending or running (for the Run Scan capability).</summary>
    Task<bool> HasActiveCrawlAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>One page of non-archived websites with latest scan, latest stored health score and open issue count, in a single grouped query.</summary>
    Task<IReadOnlyList<WebsiteOverviewRow>> ListWebsiteOverviewAsync(Guid organizationId, Guid? websiteId, int skip, int take, CancellationToken ct = default);

    /// <summary>The latest completed snapshot that carries an overall score, per non-archived website.</summary>
    Task<IReadOnlyList<HealthSnapshotRow>> ListLatestHealthAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);

    /// <summary>Snapshot comparisons (new/resolved/regressed) created in [startUtc, endUtc), bounded.</summary>
    Task<IReadOnlyList<TrendComparisonRow>> ListTrendComparisonsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken ct = default);

    /// <summary>Completed audit snapshots (total issues) created in [startUtc, endUtc), bounded.</summary>
    Task<IReadOnlyList<TrendSnapshotRow>> ListTrendSnapshotsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset startUtc, DateTimeOffset endUtc, CancellationToken ct = default);

    /// <summary>Newest-first events from the existing audit/activity tables (fix, CMS, completed crawls). Whitelisted columns only.</summary>
    Task<IReadOnlyList<ActivityRow>> ListRecentActivityAsync(Guid organizationId, Guid? websiteId, int limit, CancellationToken ct = default);

}
