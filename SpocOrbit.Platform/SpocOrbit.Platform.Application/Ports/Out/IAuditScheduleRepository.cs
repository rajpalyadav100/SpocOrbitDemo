using SpocOrbit.Platform.Application.Models.AuditSchedule;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-013 F2: organization-scoped schedule management over crawl_schedules (the scheduler itself keeps using ICrawlScheduleRepository).</summary>
public interface IAuditScheduleRepository
{
    Task<RowPage<AuditScheduleRow>> ListAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<AuditScheduleRow?> GetAsync(Guid organizationId, Guid scheduleId, CancellationToken ct = default);
    Task<AuditScheduleRow?> GetByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Creates the website's schedule (Active, enabled) or overwrites its configuration; an existing schedule keeps its status and owner.</summary>
    Task<AuditScheduleRow> UpsertAsync(AuditScheduleSave schedule, CancellationToken ct = default);

    /// <summary>Returns rows affected (0 when the schedule is not this organization's).</summary>
    Task<int> SetStatusAsync(Guid organizationId, Guid scheduleId, string status, bool enabled, DateTimeOffset? nextRunAt, CancellationToken ct = default);

    /// <summary>Stores the outcome of the latest scheduled run; <paramref name="disable"/> turns the schedule off (too many failures).</summary>
    Task RecordRunAsync(Guid scheduleId, string runStatus, string? error, Guid? jobId, int consecutiveFailures, bool disable, CancellationToken ct = default);

    Task<RowPage<AuditScheduleExecutionRow>> ListExecutionsAsync(Guid organizationId, Guid scheduleId, int page, int pageSize, CancellationToken ct = default);
}
