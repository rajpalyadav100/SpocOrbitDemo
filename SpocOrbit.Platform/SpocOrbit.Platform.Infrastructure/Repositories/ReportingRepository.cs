using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class ReportingRepository : IReportingRepository
{
    private readonly DapperDataAccess _db;
    public ReportingRepository(DapperDataAccess db) => _db = db;

    private const string ReportColumns =
        """
        id AS Id, website_id AS WebsiteId, comparison_id AS ComparisonId, period_start AS PeriodStart,
        period_end AS PeriodEnd, new_count AS NewCount, resolved_count AS ResolvedCount,
        regressed_count AS RegressedCount, unchanged_count AS UnchangedCount,
        has_critical_issues AS HasCriticalIssues, summary AS Summary, generated_at AS GeneratedAt
        """;

    // T-SQL OUTPUT needs the inserted. prefix on every column (OUTPUT replaces RETURNING).
    private const string ReportOutputColumns =
        """
        inserted.id AS Id, inserted.website_id AS WebsiteId, inserted.comparison_id AS ComparisonId,
        inserted.period_start AS PeriodStart, inserted.period_end AS PeriodEnd, inserted.new_count AS NewCount,
        inserted.resolved_count AS ResolvedCount, inserted.regressed_count AS RegressedCount,
        inserted.unchanged_count AS UnchangedCount, inserted.has_critical_issues AS HasCriticalIssues,
        inserted.summary AS Summary, inserted.generated_at AS GeneratedAt
        """;

    public async Task<WeeklyReportRow?> GetLastReportAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<WeeklyReportRow>(
            $"""
             SELECT TOP (1) {ReportColumns} FROM weekly_reports
             WHERE organization_id = @organizationId AND website_id = @websiteId
             ORDER BY generated_at DESC
             """,
            new { organizationId, websiteId }, ct);
        return rows.FirstOrDefault();
    }

    public async Task<WeeklyReportRow> SaveReportAsync(Guid organizationId, Guid websiteId, Guid? comparisonId,
        DateTimeOffset periodStart, DateTimeOffset periodEnd, int newCount, int resolvedCount, int regressedCount,
        int unchangedCount, bool hasCriticalIssues, string summary, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<WeeklyReportRow>(
            $"""
             INSERT INTO weekly_reports
                 (id, organization_id, website_id, comparison_id, period_start, period_end, new_count,
                  resolved_count, regressed_count, unchanged_count, has_critical_issues, summary)
             OUTPUT {ReportOutputColumns}
             VALUES
                 (@id, @organizationId, @websiteId, @comparisonId, @periodStart, @periodEnd, @newCount,
                  @resolvedCount, @regressedCount, @unchangedCount, @hasCriticalIssues, @summary)
             """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId, comparisonId, periodStart, periodEnd,
                newCount, resolvedCount, regressedCount, unchangedCount, hasCriticalIssues, summary
            }, ct);
        return rows.First();
    }

    public Task<IReadOnlyList<WeeklyReportRow>> ListReportsAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default) =>
        _db.QueryAsync<WeeklyReportRow>(
            $"""
             SELECT TOP (@limit) {ReportColumns} FROM weekly_reports
             WHERE organization_id = @organizationId AND website_id = @websiteId
             ORDER BY generated_at DESC
             """,
            new { organizationId, websiteId, limit }, ct);

    public async Task<WeeklyReportRow?> GetReportByIdAsync(Guid organizationId, Guid reportId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<WeeklyReportRow>(
            $"""
             SELECT {ReportColumns} FROM weekly_reports
             WHERE id = @reportId AND organization_id = @organizationId
             """,
            new { reportId, organizationId }, ct);
        return rows.FirstOrDefault();
    }

    public async Task<Guid?> TryReserveDeliveryAsync(Guid organizationId, Guid websiteId, Guid userId, ReportDeliveryType type,
        string dedupKey, Guid? weeklyReportId, Guid? comparisonId, CancellationToken ct = default)
    {
        // INSERT ... WHERE NOT EXISTS + OUTPUT is the atomic "reserve or skip" primitive (the T-SQL
        // equivalent of ON CONFLICT DO NOTHING RETURNING). UPDLOCK + HOLDLOCK takes a key-range lock so a
        // concurrent reserve waits instead of racing; the unique index on
        // (organization_id, website_id, user_id, dedup_key) remains the hard guarantee of no duplicate send.
        var rows = await _db.QueryAsync<Guid>(
            """
            INSERT INTO report_deliveries
                (id, organization_id, website_id, user_id, report_type, dedup_key, weekly_report_id, comparison_id, status, attempt_count)
            OUTPUT inserted.id
            SELECT @id, @organizationId, @websiteId, @userId, @reportType, @dedupKey, @weeklyReportId, @comparisonId, 0, 1
            WHERE NOT EXISTS (
                SELECT 1 FROM report_deliveries WITH (UPDLOCK, HOLDLOCK)
                WHERE organization_id = @organizationId AND website_id = @websiteId
                  AND user_id = @userId AND dedup_key = @dedupKey)
            """,
            new
            {
                id = Guid.NewGuid(), organizationId, websiteId, userId, reportType = type.ToString(),
                dedupKey, weeklyReportId, comparisonId
            }, ct);

        return rows.FirstOrDefault();
    }

    public Task MarkDeliveredAsync(Guid deliveryId, string? providerMessageId, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE report_deliveries
            SET status = 1, provider_message_id = @providerMessageId, sent_at = SYSDATETIMEOFFSET(), updated_at = SYSDATETIMEOFFSET()
            WHERE id = @deliveryId
            """,
            new { deliveryId, providerMessageId }, ct);

    public Task MarkFailedAsync(Guid deliveryId, string error, CancellationToken ct = default) =>
        _db.ExecuteAsync(
            """
            UPDATE report_deliveries
            SET status = 2, error = @error, updated_at = SYSDATETIMEOFFSET()
            WHERE id = @deliveryId
            """,
            new { deliveryId, error }, ct);

    public Task<IReadOnlyList<DeliveryStatusDto>> ListDeliveriesForReportAsync(Guid organizationId, Guid weeklyReportId, CancellationToken ct = default) =>
        _db.QueryAsync<DeliveryStatusDto>(
            """
            SELECT rd.user_id AS UserId, u.email AS Email, rd.report_type AS ReportType,
                   CASE rd.status WHEN 0 THEN 'Pending' WHEN 1 THEN 'Sent' ELSE 'Failed' END AS Status,
                   rd.error AS Error, rd.sent_at AS SentAt
            FROM report_deliveries rd
            JOIN users u ON u.id = rd.user_id
            WHERE rd.organization_id = @organizationId AND rd.weekly_report_id = @weeklyReportId
            ORDER BY rd.created_at
            """,
            new { organizationId, weeklyReportId }, ct);
}
