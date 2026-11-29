using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditNotifications;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-013 F2: audit notification preferences and delivery history/retry over notification_preferences and report_deliveries.</summary>
public interface IAuditNotificationRepository
{
    /// <summary>Defaults (everything on except the scheduled-run notice) when the user has no row yet.</summary>
    Task<AuditNotificationPreferenceRow> GetPreferencesAsync(Guid organizationId, Guid userId, CancellationToken ct = default);
    Task<AuditNotificationPreferenceRow> UpsertPreferencesAsync(Guid organizationId, Guid userId, AuditNotificationPreferenceRow preferences, CancellationToken ct = default);

    /// <summary>New/resolved/regressed transitions recorded by the audit (Flow 1 lifecycle events).</summary>
    Task<LifecycleCountsRow> GetJobLifecycleCountsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>DG-ON-018: issue totals and score of this crawl job's own audit snapshot (tenant- and website-scoped); null when none exists.</summary>
    Task<CrawlReportSummaryRow?> GetJobReportSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>
    /// GAP-16: the top <paramref name="limit"/> issue types of this crawl job's own audit snapshot (tenant- and website-scoped), grouped by
    /// rule and ordered by worst severity, then affected pages, then occurrences, then rule code. Empty when the job has no snapshot.
    /// </summary>
    Task<IReadOnlyList<CrawlReportTopIssueRow>> GetJobTopIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int limit, CancellationToken ct = default);

    /// <summary>DG-ON-018: the latest run of each On-Page module for this crawl job (tenant-scoped), from each module's own run table.</summary>
    Task<IReadOnlyList<CrawlModuleResultRow>> GetJobModuleResultsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Failed audit-event deliveries that still have attempts left and have waited long enough.</summary>
    Task<IReadOnlyList<RetryableDeliveryRow>> ListRetryableAsync(int maxAttempts, DateTimeOffset failedBefore, int limit, CancellationToken ct = default);

    /// <summary>Atomically moves a Failed delivery back to Pending and counts the attempt; false when another worker already took it.</summary>
    Task<bool> TryBeginRetryAsync(Guid deliveryId, int expectedAttempt, CancellationToken ct = default);

    Task<RowPage<AuditNotificationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default);
}
