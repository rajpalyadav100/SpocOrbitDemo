using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.PersistentAdapters.SqlServer;

namespace SpocOrbit.Platform.Infrastructure.Repositories;

public sealed class NotificationPreferenceRepository : INotificationPreferenceRepository
{
    private readonly DapperDataAccess _db;
    public NotificationPreferenceRepository(DapperDataAccess db) => _db = db;

    public async Task<NotificationPreferenceRow> GetAsync(Guid organizationId, Guid userId, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<NotificationPreferenceRow>(
            """
            SELECT user_id AS UserId, weekly_report_enabled AS WeeklyReportEnabled, critical_alerts_enabled AS CriticalAlertsEnabled
            FROM notification_preferences
            WHERE organization_id = @organizationId AND user_id = @userId
            """,
            new { organizationId, userId }, ct);

        // No row yet = defaults (both enabled) — opt-out, not opt-in, so a new member never silently
        // misses a critical alert just because they haven't visited the settings page.
        return rows.FirstOrDefault() ?? new NotificationPreferenceRow
        {
            UserId = userId, WeeklyReportEnabled = true, CriticalAlertsEnabled = true
        };
    }

    public async Task<NotificationPreferenceRow> UpsertAsync(Guid organizationId, Guid userId, bool weeklyReportEnabled,
        bool criticalAlertsEnabled, CancellationToken ct = default)
    {
        var rows = await _db.QueryAsync<NotificationPreferenceRow>(
            """
            MERGE notification_preferences WITH (HOLDLOCK) AS t
            USING (SELECT @organizationId AS organization_id, @userId AS user_id) AS s
                ON t.organization_id = s.organization_id AND t.user_id = s.user_id
            WHEN MATCHED THEN
                UPDATE SET weekly_report_enabled = @weeklyReportEnabled,
                    critical_alerts_enabled = @criticalAlertsEnabled,
                    updated_at = SYSDATETIMEOFFSET()
            WHEN NOT MATCHED THEN
                INSERT (id, organization_id, user_id, weekly_report_enabled, critical_alerts_enabled)
                VALUES (@id, @organizationId, @userId, @weeklyReportEnabled, @criticalAlertsEnabled)
            OUTPUT inserted.user_id AS UserId, inserted.weekly_report_enabled AS WeeklyReportEnabled,
                   inserted.critical_alerts_enabled AS CriticalAlertsEnabled;
            """,
            new { id = Guid.NewGuid(), organizationId, userId, weeklyReportEnabled, criticalAlertsEnabled }, ct);

        return rows.First();
    }
}
