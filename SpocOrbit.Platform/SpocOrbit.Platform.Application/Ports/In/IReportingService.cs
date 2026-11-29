using SpocOrbit.Platform.Application.Models.Notifications;

namespace SpocOrbit.Platform.Application.Ports.In;

public interface IReportingService
{
    /// <summary>Called once, right after a crawl comparison is saved (DG-MON-002). Checks the
    /// critical-alert rule against the just-saved comparison and, if a weekly report is due for this
    /// website, generates and sends one. Best-effort: never throws.</summary>
    Task ProcessComparisonAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<IReadOnlyList<WeeklyReportDto>> GetReportsAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default);

    Task<WeeklyReportDto> GetReportAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);

    /// <summary>Delivery status per recipient for one report — the "email preview/status" frontend task.</summary>
    Task<IReadOnlyList<DeliveryStatusDto>> GetDeliveryStatusAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);
}

public interface INotificationPreferenceService
{
    Task<NotificationPreferenceDto> GetAsync(Guid organizationId, Guid userId, CancellationToken ct = default);

    Task<NotificationPreferenceDto> UpdateAsync(Guid organizationId, Guid userId, bool weeklyReportEnabled,
        bool criticalAlertsEnabled, CancellationToken ct = default);
}
