using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>BE-DASH-001: read-only aggregates over existing tables (no dashboard table, no duplicated aggregate). Every statement filters
/// <c>organization_id</c>; the website overview is one grouped statement for the page (no per-row round trips); series and activity
/// reads are bounded. Statuses: website Active=0/Archived=2, crawl Pending=0/Running=1/Completed=2, finding Resolved=1.</summary>
public sealed class DashboardRepository : IDashboardRepository
{
    private const int SeriesCap = 5000;

    // "Current" findings follow the Problems dashboard rule: classified as current (or not yet classified), not Resolved by change
    // status or by workflow status.
    private const string CurrentFinding =
        """
        (f.is_current = 1 OR f.change_status IS NULL)
        AND (f.change_status IS NULL OR f.change_status <> 'Resolved')
        AND f.status <> 1
        """;

    private readonly DapperDataAccess _db;
    private readonly DashboardOptions _options;

    public DashboardRepository(DapperDataAccess db, DashboardOptions options)
    {
        _db = db;
        _options = options;
    }

    private int Timeout => _options.StatementTimeoutSeconds;

    public async Task<int> CountMonitoredWebsitesAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM websites
            WHERE organization_id = @organizationId AND status = 0 AND (@websiteId IS NULL OR id = @websiteId)
            """,
            new { organizationId, websiteId }, ct, "Dashboard.Monitored", Timeout);

    public async Task<int> CountCompletedScansAsync(Guid organizationId, Guid? websiteId, DateTimeOffset startUtc, DateTimeOffset endUtc,
        CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT COUNT(*) FROM crawl_jobs
            WHERE organization_id = @organizationId AND status = 2
              AND completed_at >= @startUtc AND completed_at < @endUtc
              AND (@websiteId IS NULL OR website_id = @websiteId)
            """,
            new { organizationId, websiteId, startUtc, endUtc }, ct, "Dashboard.WeeklyScans", Timeout);

    public async Task<bool> HasActiveCrawlAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<int>(
            """
            SELECT CASE WHEN EXISTS (SELECT 1 FROM crawl_jobs
                                     WHERE organization_id = @organizationId AND website_id = @websiteId AND status IN (0, 1))
                        THEN 1 ELSE 0 END
            """,
            new { organizationId, websiteId }, ct, "Dashboard.ActiveCrawl", Timeout) == 1;

    public Task<IReadOnlyList<WebsiteOverviewRow>> ListWebsiteOverviewAsync(Guid organizationId, Guid? websiteId, int skip, int take,
        CancellationToken ct = default) =>
        _db.QueryAsync<WebsiteOverviewRow>(
            $"""
             WITH paged AS (
                 SELECT w.id, w.name, w.url, w.status, w.verification_status, COUNT(*) OVER () AS total_count
                 FROM websites w
                 WHERE w.organization_id = @organizationId AND w.status <> 2 AND (@websiteId IS NULL OR w.id = @websiteId)
                 ORDER BY w.name, w.id
                 OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY
             )
             SELECT p.id AS Id, p.name AS Name, p.url AS Url, p.status AS Status, p.verification_status AS VerificationStatus,
                    CAST(CASE WHEN EXISTS (SELECT 1 FROM crawl_schedules cs WHERE cs.website_id = p.id AND cs.enabled = 1)
                              THEN 1 ELSE 0 END AS BIT) AS ScheduleEnabled,
                    (SELECT MAX(cj.completed_at) FROM crawl_jobs cj
                      WHERE cj.organization_id = @organizationId AND cj.website_id = p.id AND cj.status = 2) AS LastScanAt,
                    (SELECT TOP (1) s.overall_score FROM seo_audit_snapshots s
                      WHERE s.organization_id = @organizationId AND s.website_id = p.id
                        AND s.audit_status = N'Completed' AND s.overall_score IS NOT NULL
                      ORDER BY s.snapshot_created_at DESC, s.id DESC) AS HealthScore,
                    (SELECT COUNT(*) FROM seo_findings f
                      WHERE f.organization_id = @organizationId AND f.website_id = p.id AND {CurrentFinding}
                        AND {SeoRuleOwnershipSql.NotSuperseded("f.rule_code")})
                    + (SELECT COUNT(*) FROM a11y_findings f
                      WHERE f.organization_id = @organizationId AND f.website_id = p.id AND {CurrentFinding}) AS OpenIssues,
                    p.total_count AS TotalCount
             FROM paged p
             ORDER BY p.name, p.id
             """,
            new { organizationId, websiteId, skip, take }, ct, "Dashboard.Websites", Timeout);

    public Task<IReadOnlyList<HealthSnapshotRow>> ListLatestHealthAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default) =>
        _db.QueryAsync<HealthSnapshotRow>(
            """
            WITH ranked AS (
                SELECT s.website_id, s.overall_score, COALESCE(s.audit_completed_at, s.snapshot_created_at) AS completed_at,
                       ROW_NUMBER() OVER (PARTITION BY s.website_id ORDER BY s.snapshot_created_at DESC, s.id DESC) AS rn
                FROM seo_audit_snapshots s
                JOIN websites w ON w.id = s.website_id AND w.organization_id = @organizationId
                WHERE s.organization_id = @organizationId AND s.audit_status = N'Completed' AND s.overall_score IS NOT NULL
                  AND w.status <> 2 AND (@websiteId IS NULL OR s.website_id = @websiteId)
            )
            SELECT website_id AS WebsiteId, overall_score AS OverallScore, completed_at AS CompletedAt
            FROM ranked WHERE rn = 1
            """,
            new { organizationId, websiteId }, ct, "Dashboard.Health", Timeout);

    public Task<IReadOnlyList<TrendComparisonRow>> ListTrendComparisonsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset startUtc,
        DateTimeOffset endUtc, CancellationToken ct = default) =>
        _db.QueryAsync<TrendComparisonRow>(
            """
            SELECT TOP (@cap) created_at AS At, new_count AS NewCount, resolved_count AS ResolvedCount, regressed_count AS RegressedCount
            FROM seo_audit_snapshot_comparisons
            WHERE organization_id = @organizationId AND (@websiteId IS NULL OR website_id = @websiteId)
              AND created_at >= @startUtc AND created_at < @endUtc
            ORDER BY created_at DESC
            """,
            new { organizationId, websiteId, startUtc, endUtc, cap = SeriesCap }, ct, "Dashboard.TrendComparisons", Timeout);

    public Task<IReadOnlyList<TrendSnapshotRow>> ListTrendSnapshotsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset startUtc,
        DateTimeOffset endUtc, CancellationToken ct = default) =>
        _db.QueryAsync<TrendSnapshotRow>(
            """
            SELECT TOP (@cap) website_id AS WebsiteId, snapshot_created_at AS At, total_issues AS TotalIssues
            FROM seo_audit_snapshots
            WHERE organization_id = @organizationId AND audit_status = N'Completed' AND (@websiteId IS NULL OR website_id = @websiteId)
              AND snapshot_created_at >= @startUtc AND snapshot_created_at < @endUtc
            ORDER BY snapshot_created_at DESC
            """,
            new { organizationId, websiteId, startUtc, endUtc, cap = SeriesCap }, ct, "Dashboard.TrendSnapshots", Timeout);

    public Task<IReadOnlyList<ActivityRow>> ListRecentActivityAsync(Guid organizationId, Guid? websiteId, int limit, CancellationToken ct = default) =>
        // Only whitelisted columns are read: a type/action label, the website and the
        // time. Payload columns (details_json, before/after values, CMS responses, free-text details) are never selected.
        _db.QueryAsync<ActivityRow>(
            """
            SELECT TOP (@limit) x.Source, x.Action, x.Title, x.WebsiteId, x.OccurredAt
            FROM (
                SELECT * FROM (SELECT TOP (@limit) N'Fix' AS Source, f.action AS Action, CAST(NULL AS NVARCHAR(300)) AS Title, f.website_id AS WebsiteId, f.occurred_at AS OccurredAt
                               FROM fix_audit_events f
                               WHERE f.organization_id = @organizationId AND (@websiteId IS NULL OR f.website_id = @websiteId)
                               ORDER BY f.occurred_at DESC) fx
                UNION ALL
                SELECT * FROM (SELECT TOP (@limit) N'Cms' AS Source, m.action AS Action, CAST(NULL AS NVARCHAR(300)) AS Title, m.website_id AS WebsiteId, m.occurred_at AS OccurredAt
                               FROM cms_audit_events m
                               WHERE m.organization_id = @organizationId AND (@websiteId IS NULL OR m.website_id = @websiteId)
                               ORDER BY m.occurred_at DESC) cm
                UNION ALL
                SELECT * FROM (SELECT TOP (@limit) N'Crawl' AS Source, N'Completed' AS Action, CAST(NULL AS NVARCHAR(300)) AS Title, j.website_id AS WebsiteId, j.completed_at AS OccurredAt
                               FROM crawl_jobs j
                               WHERE j.organization_id = @organizationId AND j.status = 2 AND j.completed_at IS NOT NULL
                                 AND (@websiteId IS NULL OR j.website_id = @websiteId)
                               ORDER BY j.completed_at DESC) cr
            ) x
            ORDER BY x.OccurredAt DESC
            """,
            new { organizationId, websiteId, limit }, ct, "Dashboard.Activity", Timeout);

}
