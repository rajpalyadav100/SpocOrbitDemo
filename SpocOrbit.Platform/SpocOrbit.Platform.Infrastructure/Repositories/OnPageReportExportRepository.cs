using System.Text.Json;
using Microsoft.Data.SqlClient;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>
/// DG-ON-014 Flow 2: Dapper access for export jobs (onpage_report_exports) and their cleanup runs. Tenant statements filter organization_id; the worker claim follows the
/// repo's UPDLOCK, READPAST pattern with a lease; status changes are compare-and-set. Sort columns come from a fixed map, filter values are parameters, SQL text is constant.
/// File bytes are only ever selected by <see cref="GetFileAsync"/> / <see cref="GetReportFileAsync"/>, and cleanup only NULLs them: rows are never deleted.
/// </summary>
public sealed class OnPageReportExportRepository : IOnPageReportExportRepository
{
    private readonly DapperDataAccess _db;
    public OnPageReportExportRepository(DapperDataAccess db) => _db = db;

    private const string Columns =
        """
        e.id AS Id, e.organization_id AS OrganizationId, e.website_id AS WebsiteId, e.report_id AS ReportId, r.name AS ReportName, r.report_type AS ReportType,
        r.audit_snapshot_id AS AuditSnapshotId, e.name AS Name, e.format AS Format, e.dataset AS Dataset, e.filters_json AS FiltersJson, e.status AS Status,
        e.progress_percent AS ProgressPercent, e.status_history_json AS StatusHistoryJson, e.idempotency_key AS IdempotencyKey, e.requested_by AS RequestedBy,
        u.display_name AS RequestedByName, e.requested_at AS RequestedAt, e.started_at AS StartedAt, e.completed_at AS CompletedAt, e.error AS Error,
        e.error_kind AS ErrorKind, e.attempt_count AS AttemptCount, e.file_name AS FileName, e.content_type AS ContentType, e.size_bytes AS SizeBytes,
        e.checksum AS Checksum, CAST(CASE WHEN e.file_bytes IS NULL THEN 0 ELSE 1 END AS BIT) AS HasFile, e.expires_at AS ExpiresAt,
        e.file_deleted_at AS FileDeletedAt, e.archived_at AS ArchivedAt, e.download_count AS DownloadCount
        """;

    private const string From =
        "FROM onpage_report_exports e JOIN onpage_reports r ON r.id = e.report_id LEFT JOIN users u ON u.id = e.requested_by";

    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["requested"] = "e.requested_at", ["completed"] = "e.completed_at", ["name"] = "e.name", ["status"] = "e.status", ["format"] = "e.format", ["size"] = "e.size_bytes"
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> TryInsertAsync(NewOnPageExport x, CancellationToken ct = default)
    {
        try
        {
            await _db.ExecuteAsync(
                """
                INSERT INTO onpage_report_exports (id, organization_id, website_id, report_id, name, format, dataset, filters_json, status, progress_percent,
                                                   status_history_json, idempotency_key, requested_by, requested_at)
                VALUES (@Id, @OrganizationId, @WebsiteId, @ReportId, @Name, @Format, @Dataset, @FiltersJson, N'Queued', 0,
                        @StatusHistoryJson, @IdempotencyKey, @RequestedBy, @RequestedAt)
                """, x, ct);
            return true;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return false; // idempotency key or the active-export unique index already holds a row
        }
    }

    public async Task<OnPageExportRow?> GetAsync(Guid organizationId, Guid exportId, CancellationToken ct = default) =>
        (await _db.QueryAsync<OnPageExportRow>($"SELECT {Columns} {From} WHERE e.id = @exportId AND e.organization_id = @organizationId",
            new { organizationId, exportId }, ct)).FirstOrDefault();

    public async Task<OnPageExportRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid requestedBy, string idempotencyKey, CancellationToken ct = default) =>
        (await _db.QueryAsync<OnPageExportRow>(
            $"SELECT {Columns} {From} WHERE e.organization_id = @organizationId AND e.requested_by = @requestedBy AND e.idempotency_key = @idempotencyKey",
            new { organizationId, requestedBy, idempotencyKey }, ct)).FirstOrDefault();

    public async Task<OnPageExportRow?> GetActiveAsync(Guid organizationId, Guid reportId, string format, string dataset, CancellationToken ct = default) =>
        (await _db.QueryAsync<OnPageExportRow>(
            $"""
             SELECT {Columns} {From}
             WHERE e.organization_id = @organizationId AND e.report_id = @reportId AND e.format = @format AND e.dataset = @dataset
               AND e.status IN (N'Queued', N'Processing', N'Finalizing')
             """, new { organizationId, reportId, format, dataset }, ct)).FirstOrDefault();

    public async Task<RowPage<OnPageExportRow>> ListAsync(Guid organizationId, OnPageExportListFilter f, CancellationToken ct = default)
    {
        var size = Math.Clamp(f.PageSize, 1, 100);
        var offset = (Math.Max(1, f.Page) - 1) * size;
        var column = f.SortBy is not null && SortColumns.TryGetValue(f.SortBy, out var c) ? c : "e.requested_at";
        var direction = string.Equals(f.SortDirection, "asc", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";
        var search = string.IsNullOrWhiteSpace(f.Search) ? null : "%" + f.Search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[") + "%";
        var status = string.IsNullOrWhiteSpace(f.Status) || f.Status.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : f.Status;
        var format = string.IsNullOrWhiteSpace(f.Format) || f.Format.Equals("All", StringComparison.OrdinalIgnoreCase) ? null : f.Format;

        const string where =
            """
            e.organization_id = @organizationId AND (@reportId IS NULL OR e.report_id = @reportId) AND (@websiteId IS NULL OR e.website_id = @websiteId)
              AND (@search IS NULL OR e.name LIKE @search ESCAPE '\' OR r.name LIKE @search ESCAPE '\')
              AND (@status IS NULL OR e.status = @status) AND (@format IS NULL OR e.format = @format)
              AND (@status IS NOT NULL OR @includeArchived = 1 OR e.status <> N'Archived')
              AND (@fromDate IS NULL OR e.requested_at >= @fromDate) AND (@toDate IS NULL OR e.requested_at < @toDate)
            """;
        var args = new { organizationId, reportId = f.ReportId, websiteId = f.WebsiteId, search, status, format, includeArchived = f.IncludeArchived, fromDate = f.From, toDate = f.To, offset, size };

        var items = await _db.QueryAsync<OnPageExportRow>(
            $"SELECT {Columns} {From} WHERE {where} ORDER BY {column} {direction}, e.id OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY", args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>(
            $"SELECT COUNT(*) FROM onpage_report_exports e JOIN onpage_reports r ON r.id = e.report_id WHERE {where}", args, ct);
        return new RowPage<OnPageExportRow>(items, total);
    }

    public async Task<OnPageStoredFileRow?> GetFileAsync(Guid organizationId, Guid exportId, CancellationToken ct = default) =>
        (await _db.QueryAsync<OnPageStoredFileRow>(
            """
            SELECT e.id AS Id, e.organization_id AS OrganizationId, e.website_id AS WebsiteId, e.report_id AS ReportId, e.status AS Status, e.file_name AS FileName,
                   e.content_type AS ContentType, e.checksum AS Checksum, e.expires_at AS ExpiresAt, e.file_deleted_at AS FileDeletedAt, e.file_bytes AS FileBytes
            FROM onpage_report_exports e
            WHERE e.id = @exportId AND e.organization_id = @organizationId
            """, new { organizationId, exportId }, ct)).FirstOrDefault();

    public async Task<OnPageStoredFileRow?> GetReportFileAsync(Guid organizationId, Guid reportId, CancellationToken ct = default) =>
        (await _db.QueryAsync<OnPageStoredFileRow>(
            """
            SELECT r.id AS Id, r.organization_id AS OrganizationId, r.website_id AS WebsiteId, r.id AS ReportId, r.status AS Status, r.file_name AS FileName,
                   r.content_type AS ContentType, r.checksum AS Checksum, r.expires_at AS ExpiresAt, CAST(NULL AS DATETIMEOFFSET(7)) AS FileDeletedAt, r.file_bytes AS FileBytes
            FROM onpage_reports r
            WHERE r.id = @reportId AND r.organization_id = @organizationId
            """, new { organizationId, reportId }, ct)).FirstOrDefault();

    public async Task<long?> GetAverageSizeAsync(Guid organizationId, string format, string dataset, CancellationToken ct = default) =>
        await _db.QuerySingleOrDefaultAsync<long?>(
            """
            SELECT CAST(AVG(CAST(size_bytes AS DECIMAL(38, 0))) AS BIGINT)
            FROM (SELECT TOP (5) size_bytes FROM onpage_report_exports
                  WHERE organization_id = @organizationId AND format = @format AND dataset = @dataset AND status IN (N'Completed', N'Archived') AND size_bytes IS NOT NULL
                  ORDER BY completed_at DESC) x
            """, new { organizationId, format, dataset }, ct);

    public Task RecordDownloadAsync(Guid organizationId, Guid exportId, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE onpage_report_exports SET download_count = download_count + 1, last_downloaded_at = @now WHERE id = @exportId AND organization_id = @organizationId",
            new { organizationId, exportId, now }, ct);

    public async Task<OnPageExportRow?> TryClaimNextAsync(DateTimeOffset now, TimeSpan lease, int maxAttempts, CancellationToken ct = default)
    {
        var claimedId = await _db.QuerySingleOrDefaultAsync<Guid?>(
            """
            UPDATE onpage_report_exports
            SET status = N'Processing', started_at = COALESCE(started_at, @now), lease_expires_at = @leaseUntil, not_before = NULL,
                attempt_count = attempt_count + 1, progress_percent = CASE WHEN status = N'Queued' THEN 5 ELSE progress_percent END, updated_at = @now
            OUTPUT inserted.id
            WHERE id = (
                SELECT TOP (1) id FROM onpage_report_exports WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE (status = N'Queued' AND (not_before IS NULL OR not_before <= @now))
                   OR (status IN (N'Processing', N'Finalizing') AND lease_expires_at < @now AND attempt_count < @maxAttempts)
                ORDER BY requested_at, id)
            """, new { now, leaseUntil = now + lease, maxAttempts }, ct);
        if (claimedId is not { } id) return null;

        return (await _db.QueryAsync<OnPageExportRow>($"SELECT {Columns} {From} WHERE e.id = @id", new { id }, ct)).FirstOrDefault();
    }

    public async Task<bool> TransitionAsync(Guid exportId, string fromStatus, string toStatus, int progressPercent, string historyJson, string? error, string? errorKind,
        DateTimeOffset? notBefore, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE onpage_report_exports
            SET status = @toStatus, progress_percent = @progressPercent, status_history_json = @historyJson, error = @error, error_kind = @errorKind, not_before = @notBefore,
                completed_at = CASE WHEN @toStatus IN (N'Completed', N'Failed', N'Cancelled') THEN @now ELSE completed_at END,
                lease_expires_at = CASE WHEN @toStatus IN (N'Queued', N'Completed', N'Failed', N'Cancelled') THEN NULL ELSE lease_expires_at END,
                updated_at = @now
            WHERE id = @exportId AND status = @fromStatus
            """, new { exportId, fromStatus, toStatus, progressPercent, historyJson, error, errorKind, notBefore, now }, ct) > 0;

    public async Task<bool> CompleteAsync(Guid exportId, string historyJson, OnPageReportFile file, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE onpage_report_exports
            SET status = N'Completed', progress_percent = 100, status_history_json = @historyJson, error = NULL, error_kind = NULL, completed_at = @now,
                lease_expires_at = NULL, not_before = NULL, file_name = @FileName, content_type = @ContentType, size_bytes = @size, checksum = @Checksum,
                file_bytes = @Bytes, expires_at = @expiresAt, file_deleted_at = NULL, updated_at = @now
            WHERE id = @exportId AND status = N'Finalizing'
            """, new { exportId, historyJson, file.FileName, file.ContentType, size = (long)file.Bytes.Length, file.Checksum, file.Bytes, expiresAt, now }, ct) > 0;

    public Task<IReadOnlyList<OnPageExportRow>> FailExhaustedAsync(DateTimeOffset now, int maxAttempts, CancellationToken ct = default)
    {
        var entry = JsonSerializer.Serialize(new OnPageReportStatusEntryDto("Failed", now, "Generation did not finish after the allowed attempts"), Json);
        return _db.QueryAsync<OnPageExportRow>(
            """
            UPDATE onpage_report_exports
            SET status = N'Failed', progress_percent = 100, completed_at = @now, lease_expires_at = NULL, updated_at = @now, error_kind = N'Transient',
                error = N'Export generation did not finish after the allowed attempts.',
                status_history_json = JSON_MODIFY(status_history_json, N'append $', JSON_QUERY(@entry))
            OUTPUT inserted.id AS Id, inserted.organization_id AS OrganizationId, inserted.requested_by AS RequestedBy, inserted.attempt_count AS AttemptCount
            WHERE status IN (N'Processing', N'Finalizing') AND lease_expires_at < @now AND attempt_count >= @maxAttempts
            """, new { now, maxAttempts, entry }, ct);
    }

    public async Task<bool> TryCancelAsync(Guid organizationId, Guid exportId, string historyJson, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE onpage_report_exports
            SET status = N'Cancelled', progress_percent = 100, status_history_json = @historyJson, completed_at = @now, lease_expires_at = NULL, not_before = NULL, updated_at = @now
            WHERE id = @exportId AND organization_id = @organizationId AND status IN (N'Queued', N'Processing', N'Finalizing')
            """, new { organizationId, exportId, historyJson, now }, ct) > 0;

    public async Task<bool> ArchiveAsync(Guid organizationId, Guid exportId, string historyJson, DateTimeOffset now, CancellationToken ct = default) =>
        await _db.ExecuteAsync(
            """
            UPDATE onpage_report_exports
            SET status = N'Archived', status_history_json = @historyJson, file_bytes = NULL, file_deleted_at = COALESCE(file_deleted_at, @now), archived_at = @now, updated_at = @now
            WHERE id = @exportId AND organization_id = @organizationId AND status IN (N'Completed', N'Failed', N'Cancelled')
            """, new { organizationId, exportId, historyJson, now }, ct) > 0;

    // ---------------- retention cleanup ----------------

    public Task<IReadOnlyList<Guid>> ListOrganizationsWithExpiredFilesAsync(DateTimeOffset now, int limit, CancellationToken ct = default) =>
        _db.QueryAsync<Guid>(
            """
            SELECT TOP (@limit) organization_id
            FROM (SELECT DISTINCT organization_id FROM onpage_report_exports
                  WHERE file_deleted_at IS NULL AND file_bytes IS NOT NULL AND expires_at < @now) x
            """, new { now, limit }, ct);

    public Task<Guid?> TryBeginCleanupAsync(Guid organizationId, string idempotencyKey, DateTimeOffset now, DateTimeOffset staleBefore, int maxAttempts, CancellationToken ct = default) =>
        _db.QuerySingleOrDefaultAsync<Guid?>(
            """
            DECLARE @id UNIQUEIDENTIFIER = NEWID();
            IF NOT EXISTS (SELECT 1 FROM onpage_report_cleanup_runs WITH (UPDLOCK, HOLDLOCK) WHERE organization_id = @organizationId AND idempotency_key = @idempotencyKey)
            BEGIN
                INSERT INTO onpage_report_cleanup_runs (id, organization_id, idempotency_key, status, attempt_count, started_at)
                VALUES (@id, @organizationId, @idempotencyKey, N'Running', 1, @now);
                SELECT @id;
            END
            ELSE
            BEGIN
                UPDATE onpage_report_cleanup_runs
                SET status = N'Running', attempt_count = attempt_count + 1, started_at = @now, error = NULL
                OUTPUT inserted.id
                WHERE organization_id = @organizationId AND idempotency_key = @idempotencyKey AND attempt_count < @maxAttempts
                  AND (status = N'Failed' OR (status = N'Running' AND started_at < @staleBefore));
            END
            """, new { organizationId, idempotencyKey, now, staleBefore, maxAttempts }, ct);

    public async Task<OnPageExportCleanupBatch> DeleteExpiredFilesAsync(Guid organizationId, DateTimeOffset now, int batchSize, CancellationToken ct = default)
    {
        var sizes = await _db.QueryAsync<long>(
            """
            UPDATE TOP (@batchSize) onpage_report_exports
            SET file_bytes = NULL, file_deleted_at = @now, updated_at = @now
            OUTPUT COALESCE(deleted.size_bytes, 0)
            WHERE organization_id = @organizationId AND file_deleted_at IS NULL AND file_bytes IS NOT NULL AND expires_at < @now
            """, new { organizationId, now, batchSize }, ct);
        return new OnPageExportCleanupBatch(sizes.Count, sizes.Sum());
    }

    public Task CompleteCleanupAsync(Guid runId, int filesRemoved, long bytesFreed, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE onpage_report_cleanup_runs SET status = N'Completed', files_removed = @filesRemoved, bytes_freed = @bytesFreed, completed_at = @now WHERE id = @runId",
            new { runId, filesRemoved, bytesFreed, now }, ct);

    public Task FailCleanupAsync(Guid runId, string error, DateTimeOffset now, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            "UPDATE onpage_report_cleanup_runs SET status = N'Failed', error = @error, completed_at = @now WHERE id = @runId",
            new { runId, error, now }, ct);
}
