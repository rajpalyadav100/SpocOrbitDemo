using System.Text.Json;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-014: Dapper access for On-Page report requests (onpage_reports). Tenant statements filter organization_id; the worker claim follows the repo's
/// UPDLOCK, READPAST pattern with a lease. Sort columns come from a fixed map, filter values are parameters, SQL text is constant.
/// The file bytes are never part of a list or detail row (only a HasFile flag).
/// </summary>
public sealed class OnPageReportRepository : IOnPageReportRepository
{
    private readonly DapperDataAccess _db;
    public OnPageReportRepository(DapperDataAccess db) => _db = db;

    private const string Columns =
        """
        r.id AS Id, r.organization_id AS OrganizationId, r.website_id AS WebsiteId, r.audit_snapshot_id AS AuditSnapshotId, r.crawl_job_id AS CrawlJobId,
        r.name AS Name, r.report_type AS ReportType, r.export_format AS ExportFormat, r.config_json AS ConfigJson, r.sections_json AS SectionsJson,
        r.status AS Status, r.progress_percent AS ProgressPercent, r.status_history_json AS StatusHistoryJson, r.idempotency_key AS IdempotencyKey,
        r.requested_by AS RequestedBy, u.display_name AS RequestedByName, r.requested_at AS RequestedAt, r.started_at AS StartedAt,
        r.completed_at AS CompletedAt, r.error AS Error, r.attempt_count AS AttemptCount, r.file_name AS FileName, r.content_type AS ContentType,
        r.size_bytes AS SizeBytes, r.checksum AS Checksum, CAST(CASE WHEN r.file_bytes IS NULL THEN 0 ELSE 1 END AS BIT) AS HasFile,
        r.expires_at AS ExpiresAt, r.created_at AS CreatedAt
        """;

    private const string From = "FROM onpage_reports r LEFT JOIN users u ON u.id = r.requested_by";

    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["requested"] = "r.requested_at", ["completed"] = "r.completed_at", ["name"] = "r.name", ["status"] = "r.status", ["type"] = "r.report_type"
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> TryInsertAsync(NewOnPageReport r, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                INSERT INTO onpage_reports (id, organization_id, website_id, audit_snapshot_id, crawl_job_id, name, report_type, export_format, config_json,
                                            sections_json, status, progress_percent, status_history_json, idempotency_key, requested_by, requested_at)
                VALUES (@Id, @OrganizationId, @WebsiteId, @AuditSnapshotId, @CrawlJobId, @Name, @ReportType, @ExportFormat, @ConfigJson,
                        @SectionsJson, N'Queued', 0, @StatusHistoryJson, @IdempotencyKey, @RequestedBy, @RequestedAt)
                """, r, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // the (organization, requester, idempotency key) pair already exists
        }
    }

    public async Task<OnPageReportRow?> GetAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) =>
        (await _db.QueryAsync<OnPageReportRow>($"SELECT {Columns} {From} WHERE r.id = @reportId AND r.organization_id = @organizationId",
            new { organizationId, reportId }, ct)).FirstOrDefault();

    public async Task<OnPageReportRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default) =>
        (await _db.QueryAsync<OnPageReportRow>(
            $"SELECT {Columns} {From} WHERE r.organization_id = @organizationId AND r.requested_by = @requestedBy AND r.idempotency_key = @idempotencyKey",
            new { organizationId, requestedBy, idempotencyKey }, ct)).FirstOrDefault();

    public async Task<RowPage<OnPageReportRow>> ListAsync(Guid organizationId, OnPageReportListFilter f, CancellationToken ct = default)
    {
        var size = Math.Clamp(f.PageSize, 1, 100);
        var offset = (Math.Max(1, f.Page) - 1) * size;
        var column = f.SortBy is not null && SortColumns.TryGetValue(f.SortBy, out var c) ? c : "r.requested_at";
        var direction = string.Equals(f.SortDirection, "asc", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";
        var search = string.IsNullOrWhiteSpace(f.Search) ? null : "%" + f.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[") + "%";
        var status = string.IsNullOrWhiteSpace(f.Status) || f.Status.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : f.Status;
        var type = string.IsNullOrWhiteSpace(f.ReportType) || f.ReportType.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : f.ReportType;

        const string where =
            """
            r.organization_id = @organizationId AND (@websiteId IS NULL OR r.website_id = @websiteId)
              AND (@search IS NULL OR r.name LIKE @search ESCAPE '\')
              AND (@status IS NULL OR r.status = @status) AND (@type IS NULL OR r.report_type = @type)
              AND (@fromDate IS NULL OR r.requested_at >= @fromDate) AND (@toDate IS NULL OR r.requested_at < @toDate)
            """;
        var args = new { organizationId, websiteId = f.WebsiteId, search, status, type, fromDate = f.From, toDate = f.To, offset, size };

        var items = await _db.QueryAsync<OnPageReportRow>(
            $"SELECT {Columns} {From} WHERE {where} ORDER BY {column} {direction}, r.id OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY", args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>($"SELECT COUNT(*) FROM onpage_reports r WHERE {where}", args, ct);
        return new RowPage<OnPageReportRow>(items, total);
    }

    public async Task<OnPageReportOverviewRow> GetOverviewAsync(Guid organizationId, Guid? websiteId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct = default)
    {
        var args = new { organizationId, websiteId, fromDate = from, toDate = to };
        var counts = await _db.QuerySingleOrDefaultAsync<OnPageReportOverviewRow>(
            """
            SELECT COUNT(*) AS TotalReports,
                   COALESCE(SUM(CASE WHEN status = N'Completed' THEN 1 ELSE 0 END), 0) AS Completed,
                   COALESCE(SUM(CASE WHEN status IN (N'Queued', N'Processing', N'Finalizing') THEN 1 ELSE 0 END), 0) AS InProgress,
                   COALESCE(SUM(CASE WHEN status = N'Failed' THEN 1 ELSE 0 END), 0) AS Failed,
                   COALESCE(SUM(CASE WHEN status = N'Cancelled' THEN 1 ELSE 0 END), 0) AS Cancelled
            FROM onpage_reports
            WHERE organization_id = @organizationId AND (@websiteId IS NULL OR website_id = @websiteId)
              AND (@fromDate IS NULL OR requested_at >= @fromDate) AND (@toDate IS NULL OR requested_at < @toDate)
            """, args, ct) ?? new OnPageReportOverviewRow();
        counts.Downloads = await _db.QuerySingleOrDefaultAsync<long>(
            """
            SELECT CAST(COALESCE(SUM(download_count), 0) AS BIGINT)
            FROM onpage_report_exports
            WHERE organization_id = @organizationId AND (@websiteId IS NULL OR website_id = @websiteId)
              AND (@fromDate IS NULL OR requested_at >= @fromDate) AND (@toDate IS NULL OR requested_at < @toDate)
            """, args, ct);
        return counts;
    }

    public async Task<OnPageReportRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default)
    {
        var claimedId = await _db.QuerySingleOrDefaultAsync<Guid?>(
            """
            UPDATE onpage_reports
            SET status = N'Processing', started_at = COALESCE(started_at, @now), lease_expires_at = @leaseUntil,
                attempt_count = attempt_count + 1, progress_percent = CASE WHEN status = N'Queued' THEN 5 ELSE progress_percent END, updated_at = @now
            OUTPUT inserted.id
            WHERE id = (
                SELECT TOP (1) id FROM onpage_reports WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE status = N'Queued'
                   OR (status IN (N'Processing', N'Finalizing') AND lease_expires_at < @now AND attempt_count < @maxAttempts)
                ORDER BY requested_at, id)
            """, new { now, leaseUntil = now + lease, maxAttempts }, ct);
        if (claimedId is not { } id) return null;

        return (await _db.QueryAsync<OnPageReportRow>($"SELECT {Columns} {From} WHERE r.id = @id", new { id }, ct)).FirstOrDefault();
    }

    public async Task<bool> TransitionAsync(Guid reportId, string fromStatus, string toStatus, int progressPercent, string historyJson, string? error, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE onpage_reports
            SET status = @toStatus, progress_percent = @progressPercent, status_history_json = @historyJson, error = @error,
                started_at = CASE WHEN @toStatus = N'Processing' THEN COALESCE(started_at, @now) ELSE started_at END,
                completed_at = CASE WHEN @toStatus IN (N'Completed', N'Failed', N'Cancelled') THEN @now ELSE completed_at END,
                lease_expires_at = CASE WHEN @toStatus IN (N'Completed', N'Failed', N'Cancelled') THEN NULL ELSE lease_expires_at END,
                updated_at = @now
            WHERE id = @reportId AND status = @fromStatus
            """, new { reportId, fromStatus, toStatus, progressPercent, historyJson, error, now }, ct) > 0;

    public async Task<bool> CompleteAsync(Guid reportId, string historyJson, OnPageReportFile file, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE onpage_reports
            SET status = N'Completed', progress_percent = 100, status_history_json = @historyJson, error = NULL, completed_at = @now, lease_expires_at = NULL,
                file_name = @FileName, content_type = @ContentType, size_bytes = @size, checksum = @Checksum, file_bytes = @Bytes, expires_at = @expiresAt, updated_at = @now
            WHERE id = @reportId AND status = N'Finalizing'
            """, new { reportId, historyJson, file.FileName, file.ContentType, size = (long)file.Bytes.Length, file.Checksum, file.Bytes, expiresAt, now }, ct) > 0;

    public Task<IReadOnlyList<OnPageReportRow>> FailExhaustedAsync(DateTimeOffset now, int maxAttempts, CancellationToken ct = default)
    {
        var entry = JsonSerializer.Serialize(new OnPageReportStatusEntryDto("Failed", now, "Generation did not finish after the allowed attempts"), Json);
        return _db.QueryAsync<OnPageReportRow>(
            """
            UPDATE onpage_reports
            SET status = N'Failed', progress_percent = 100, completed_at = @now, lease_expires_at = NULL, updated_at = @now,
                error = N'Report generation did not finish after the allowed attempts.',
                status_history_json = JSON_MODIFY(status_history_json, N'append $', JSON_QUERY(@entry))
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.requested_by AS RequestedBy, inserted.attempt_count AS AttemptCount
            WHERE status IN (N'Processing', N'Finalizing') AND lease_expires_at < @now AND attempt_count >= @maxAttempts
            """, new { now, maxAttempts, entry }, ct);
    }

    public Task<int> DeleteExpiredFilesAsync(DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE onpage_reports SET file_bytes = NULL, updated_at = @now WHERE file_bytes IS NOT NULL AND expires_at IS NOT NULL AND expires_at < @now",
            new { now }, ct);
}
