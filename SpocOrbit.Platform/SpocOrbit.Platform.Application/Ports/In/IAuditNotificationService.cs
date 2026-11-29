using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditNotifications;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-013 F2.4/F2.5/F2.9: audit and issue-lifecycle notification events. Uses the existing notification preferences, recipients
/// (organization members), IEmailSender and report_deliveries (dedupe, status, retry). Kept separate from IReportingService only so
/// that interface and its implementations stay unchanged.
/// </summary>
public interface IAuditNotificationService
{
    /// <summary>Best-effort and idempotent: never throws. Sends completed/partial/failed plus new/resolved/regressed issue notices for a finished audit.</summary>
    Task NotifyJobFinishedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>
    /// DG-ON-018: best-effort and idempotent, never throws. Emails the crawl completion report to opted-in members once the job is final
    /// (Completed or Failed) and its post-crawl run, if any, is Done; otherwise does nothing (the post-crawl worker calls it again).
    /// </summary>
    Task NotifyCrawlReportAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Best-effort: tells opted-in administrators that a scheduled audit has been started.</summary>
    Task NotifyScheduledRunAsync(Guid organizationId, Guid websiteId, Guid scheduleId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Re-sends failed deliveries that have attempts left. Returns how many were attempted.</summary>
    Task<int> RetryFailedDeliveriesAsync(int maxAttempts, TimeSpan minWait, int batchSize, CancellationToken ct = default);

    Task<AuditNotificationPreferencesDto> GetPreferencesAsync(Guid organizationId, Guid userId, CancellationToken ct = default);
    Task<AuditNotificationPreferencesDto> UpdatePreferencesAsync(Guid organizationId, Guid userId, AuditNotificationPreferencesDto preferences, CancellationToken ct = default);
    Task<PagedResult<AuditNotificationHistoryDto>> ListHistoryAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default);
}
