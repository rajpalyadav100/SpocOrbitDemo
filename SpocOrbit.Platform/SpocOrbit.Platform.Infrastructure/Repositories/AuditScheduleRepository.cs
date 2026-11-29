using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

/// <summary>DG-ON-013 F2: organization-scoped schedule management over crawl_schedules (one schedule per website). Every statement filters organization_id.</summary>
public sealed class AuditScheduleRepository : IAuditScheduleRepository
{
    private readonly DapperDataAccess _db;
    public AuditScheduleRepository(DapperDataAccess db) => _db = db;

    private const string Columns =
        """
        s.id AS Id, s.organization_id AS OrganizationId, s.website_id AS WebsiteId, w.name AS WebsiteName, s.name AS Name,
        s.frequency AS Frequency, s.enabled AS Enabled, s.status AS Status, s.timezone AS Timezone, s.day_of_week AS DayOfWeek,
        s.day_of_month AS DayOfMonth, s.time_of_day AS TimeOfDay, s.page_scope AS PageScope, s.selected_pages_json AS SelectedPagesJson,
        s.next_run_at AS NextRunAt, s.last_run_at AS LastRunAt, s.last_run_status AS LastRunStatus, s.last_error AS LastError,
        s.last_job_id AS LastJobId, s.consecutive_failures AS ConsecutiveFailures, s.created_by AS CreatedBy, s.created_at AS CreatedAt
        """;

    private static (int Size, int Offset) Paging(int page, int pageSize)
    {
        var size = Math.Clamp(pageSize, 1, 100);
        return (size, (Math.Max(1, page) - 1) * size);
    }

    public async Task<RowPage<AuditScheduleRow>> ListAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var (size, offset) = Paging(page, pageSize);
        const string where =
            """
            s.organization_id = @organizationId AND (@websiteId IS NULL OR s.website_id = @websiteId)
              AND ((@status IS NULL AND s.status <> N'Archived') OR s.status = @status)
            """;
        var args = new { organizationId, websiteId, status, offset, size };

        var items = await _db.QueryAsync<AuditScheduleRow>(
            $"""
             SELECT {Columns} FROM crawl_schedules s JOIN websites w ON w.id = s.website_id
             WHERE {where}
             ORDER BY w.name, s.created_at, s.id
             OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
             """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>(
            $"SELECT COUNT(*) FROM crawl_schedules s WHERE {where}", args, ct);
        return new RowPage<AuditScheduleRow>(items, total);
    }

    public async Task<AuditScheduleRow?> GetAsync(Guid organizationId, Guid scheduleId, CancellationToken ct = default) =>
        (await _db.QueryAsync<AuditScheduleRow>(
            $"SELECT {Columns} FROM crawl_schedules s JOIN websites w ON w.id = s.website_id WHERE s.id = @scheduleId AND s.organization_id = @organizationId",
            new { organizationId, scheduleId }, ct)).FirstOrDefault();

    public async Task<AuditScheduleRow?> GetByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
        (await _db.QueryAsync<AuditScheduleRow>(
            $"SELECT {Columns} FROM crawl_schedules s JOIN websites w ON w.id = s.website_id WHERE s.website_id = @websiteId AND s.organization_id = @organizationId",
            new { organizationId, websiteId }, ct)).FirstOrDefault();

    public async Task<AuditScheduleRow> UpsertAsync(AuditScheduleSave s, CancellationToken ct = default)
    {
        await _db.ExecuteAsync(
            """
            MERGE crawl_schedules WITH (HOLDLOCK) AS t
            USING (SELECT @WebsiteId AS website_id) AS src
                ON t.website_id = src.website_id
            WHEN MATCHED AND t.organization_id = @OrganizationId THEN
                UPDATE SET name = @Name, frequency = @Frequency, timezone = @Timezone, day_of_week = @DayOfWeek, day_of_month = @DayOfMonth,
                           time_of_day = @TimeOfDay, page_scope = @PageScope, selected_pages_json = @SelectedPagesJson,
                           next_run_at = @NextRunAt,
                           -- GAP-09: same rule as the crawl-settings save: saving an active schedule clears its failure count.
                           consecutive_failures = CASE WHEN t.status = N'Active' THEN 0 ELSE t.consecutive_failures END,
                           updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, website_id, organization_id, name, frequency, enabled, status, timezone, day_of_week, day_of_month, time_of_day,
                        page_scope, selected_pages_json, next_run_at, created_by)
                VALUES (@Id, @WebsiteId, @OrganizationId, @Name, @Frequency, 1, N'Active', @Timezone, @DayOfWeek, @DayOfMonth, @TimeOfDay,
                        @PageScope, @SelectedPagesJson, @NextRunAt, @CreatedBy);
            """,
            new
            {
                s.Id, s.OrganizationId, s.WebsiteId, s.Name, s.Frequency, s.Timezone, s.DayOfWeek, s.DayOfMonth, s.TimeOfDay,
                s.PageScope, s.SelectedPagesJson, s.NextRunAt, s.CreatedBy
            }, ct);

        return (await GetByWebsiteAsync(s.OrganizationId, s.WebsiteId, ct))!;
    }

    public Task<int> SetStatusAsync(Guid organizationId, Guid scheduleId, string status, bool enabled, DateTimeOffset? nextRunAt, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE crawl_schedules
            SET status = @status, enabled = @enabled,
                next_run_at = CASE WHEN @status = N'Active' THEN @nextRunAt WHEN @status = N'Archived' THEN NULL ELSE next_run_at END,
                consecutive_failures = CASE WHEN @status = N'Active' THEN 0 ELSE consecutive_failures END,
                updated_at = SYSDATETIMEOFFSET()
            WHERE id = @scheduleId AND organization_id = @organizationId
            """,
            new { organizationId, scheduleId, status, enabled, nextRunAt }, ct);

    public Task RecordRunAsync(Guid scheduleId, string runStatus, string? error, Guid? jobId, int consecutiveFailures, bool disable, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE crawl_schedules
            SET last_run_status = @runStatus, last_error = @error, last_job_id = COALESCE(@jobId, last_job_id),
                consecutive_failures = @consecutiveFailures,
                enabled = CASE WHEN @disable = 1 THEN 0 ELSE enabled END,
                status = CASE WHEN @disable = 1 THEN N'Disabled' ELSE status END,
                updated_at = SYSDATETIMEOFFSET()
            WHERE id = @scheduleId
            """,
            new { scheduleId, runStatus, error, jobId, consecutiveFailures, disable }, ct);

    public async Task<RowPage<AuditScheduleExecutionRow>> ListExecutionsAsync(Guid organizationId, Guid scheduleId, int page, int pageSize, CancellationToken ct = default)
    {
        var (size, offset) = Paging(page, pageSize);
        var args = new { organizationId, scheduleId, offset, size };
        var items = await _db.QueryAsync<AuditScheduleExecutionRow>(
            """
            SELECT j.id AS JobId, j.status AS Status, j.requested_at AS RequestedAt, j.started_at AS StartedAt, j.completed_at AS CompletedAt,
                   j.pages_crawled AS PagesCrawled, j.error AS Error, sn.id AS SnapshotId
            FROM crawl_jobs j
            LEFT JOIN seo_audit_snapshots sn ON sn.crawl_job_id = j.id AND sn.organization_id = j.organization_id
            WHERE j.organization_id = @organizationId AND j.schedule_id = @scheduleId
            ORDER BY j.requested_at DESC, j.id
            OFFSET @offset ROWS FETCH NEXT @size ROWS ONLY
            """, args, ct);
        var total = await _db.QuerySingleOrDefaultAsync<long>(
            "SELECT COUNT(*) FROM crawl_jobs WHERE organization_id = @organizationId AND schedule_id = @scheduleId", args, ct);
        return new RowPage<AuditScheduleExecutionRow>(items, total);
    }
}
