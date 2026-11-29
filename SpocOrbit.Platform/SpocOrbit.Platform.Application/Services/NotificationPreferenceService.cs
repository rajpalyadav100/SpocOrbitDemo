using SpocOrbit.Platform.Application.Models.Notifications;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Application.Services;

public sealed class NotificationPreferenceService : INotificationPreferenceService
{
    private readonly INotificationPreferenceRepository _repo;
    public NotificationPreferenceService(INotificationPreferenceRepository repo) => _repo = repo;

    public async Task<NotificationPreferenceDto> GetAsync(Guid organizationId, Guid userId, CancellationToken ct = default)
    {
        var row = await _repo.GetAsync(organizationId, userId, ct);
        return new NotificationPreferenceDto(row.WeeklyReportEnabled, row.CriticalAlertsEnabled);
    }

    public async Task<NotificationPreferenceDto> UpdateAsync(Guid organizationId, Guid userId, bool weeklyReportEnabled,
        bool criticalAlertsEnabled, CancellationToken ct = default)
    {
        var row = await _repo.UpsertAsync(organizationId, userId, weeklyReportEnabled, criticalAlertsEnabled, ct);
        return new NotificationPreferenceDto(row.WeeklyReportEnabled, row.CriticalAlertsEnabled);
    }
}
