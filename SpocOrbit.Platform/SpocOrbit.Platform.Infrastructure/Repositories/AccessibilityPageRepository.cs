using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>BE-A11Y-001: accessibility scan status on <c>crawl_pages</c>. crawl_pages has no organization_id,
/// so every read joins <c>crawl_jobs</c> and filters organization + website there (tenant isolation).</summary>
public sealed class AccessibilityPageRepository : IAccessibilityPageRepository
{
    private readonly DapperDataAccess _db;
    public AccessibilityPageRepository(DapperDataAccess db) => _db = db;

    public Task SetScanResultAsync(Guid crawlPageId, string status, int? durationMs, int? violationCount, int? incompleteCount,
        string? errorCode, string? axeVersion, DateTimeOffset? scannedAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE crawl_pages
            SET a11y_status = @status, a11y_duration_ms = @durationMs, a11y_violation_count = @violationCount,
                a11y_incomplete_count = @incompleteCount, a11y_error_code = @errorCode,
                a11y_axe_version = @axeVersion, a11y_scanned_at = @scannedAt
            WHERE id = @crawlPageId
            """,
            new { crawlPageId, status, durationMs, violationCount, incompleteCount, errorCode, axeVersion, scannedAt }, ct);

    private const string From =
        """
        FROM crawl_pages p
        JOIN crawl_jobs j ON j.id = p.crawl_job_id
        WHERE j.organization_id = @organizationId AND j.website_id = @websiteId AND p.crawl_job_id = @crawlJobId
        """;

    public async Task<(IReadOnlyList<A11yPageRow> Items, long TotalCount)> ListAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, string? status, PageRequest page, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, crawlJobId, status, offset = page.Offset, pageSize = page.PageSize };

        var total = await _db.QuerySingleOrDefaultAsync<int>(
            $"SELECT COUNT(*) {From} AND (@status IS NULL OR p.a11y_status = @status)", args, ct);

        var items = await _db.QueryAsync<A11yPageRow>(
            $"""
             SELECT p.id AS CrawlPageId, p.url AS Url, p.a11y_status AS A11yStatus, p.a11y_duration_ms AS DurationMs,
                    p.a11y_violation_count AS ViolationCount, p.a11y_incomplete_count AS IncompleteCount,
                    p.a11y_error_code AS ErrorCode, p.a11y_scanned_at AS ScannedAt
             {From} AND (@status IS NULL OR p.a11y_status = @status)
             ORDER BY p.url, p.id
             OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
             """,
            args, ct);

        return (items, total);
    }

    public Task<IReadOnlyList<A11yPageStatusCountRow>> GetStatusCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        CancellationToken ct = default) =>
        _db.QueryAsync<A11yPageStatusCountRow>(
            $"SELECT p.a11y_status AS A11yStatus, COUNT(*) AS PageCount {From} GROUP BY p.a11y_status",
            new { organizationId, websiteId, crawlJobId }, ct);

    public Task<A11yScanMetaRow?> GetScanMetaAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<A11yScanMetaRow>(
            $"SELECT MAX(p.a11y_scanned_at) AS ScannedAt, MAX(p.a11y_axe_version) AS AxeVersion {From} AND p.a11y_status = 'Scanned'",
            new { organizationId, websiteId, crawlJobId }, ct);
}
