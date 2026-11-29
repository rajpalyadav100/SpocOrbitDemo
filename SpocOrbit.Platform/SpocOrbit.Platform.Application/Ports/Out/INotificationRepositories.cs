using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface INotificationPreferenceRepository
{
    /// <summary>Defaults (both enabled) if the user has never set a preference — opt-out, not opt-in,
    /// so a new team member doesn't silently miss critical alerts.</summary>
    Task<NotificationPreferenceRow> GetAsync(Guid organizationId, Guid userId, CancellationToken ct = default);

    Task<NotificationPreferenceRow> UpsertAsync(Guid organizationId, Guid userId, bool weeklyReportEnabled,
        bool criticalAlertsEnabled, CancellationToken ct = default);
}

public interface IReportingRepository
{
    Task<WeeklyReportRow?> GetLastReportAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<WeeklyReportRow> SaveReportAsync(Guid organizationId, Guid websiteId, Guid? comparisonId,
        DateTimeOffset periodStart, DateTimeOffset periodEnd, int newCount, int resolvedCount, int regressedCount,
        int unchangedCount, bool hasCriticalIssues, string summary, CancellationToken ct = default);

    Task<IReadOnlyList<WeeklyReportRow>> ListReportsAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default);

    Task<WeeklyReportRow?> GetReportByIdAsync(Guid organizationId, Guid reportId, CancellationToken ct = default);

    /// <summary>Reserves a delivery slot for (user, dedup key) as Pending — returns null if one
    /// already exists (the unique index on the dedup key is what actually enforces "never send the
    /// same notification twice", this is the read-check before attempting to reserve it).</summary>
    Task<Guid?> TryReserveDeliveryAsync(Guid organizationId, Guid websiteId, Guid userId, ReportDeliveryType type,
        string dedupKey, Guid? weeklyReportId, Guid? comparisonId, CancellationToken ct = default);

    Task MarkDeliveredAsync(Guid deliveryId, string? providerMessageId, CancellationToken ct = default);

    Task MarkFailedAsync(Guid deliveryId, string error, CancellationToken ct = default);

    Task<IReadOnlyList<DeliveryStatusDto>> ListDeliveriesForReportAsync(Guid organizationId, Guid weeklyReportId, CancellationToken ct = default);
}
