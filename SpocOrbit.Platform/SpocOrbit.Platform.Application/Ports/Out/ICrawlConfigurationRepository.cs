using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Domain.Entities.Crawling;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-002: tenant-scoped access to seo_audit_configurations (one active configuration per website).</summary>
public interface ICrawlConfigurationRepository
{
    Task<CrawlConfigurationRow?> GetByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<CrawlConfigurationRow?> GetAsync(Guid organizationId, Guid configurationId, CancellationToken ct = default);

    /// <summary>Inserts the configuration, or updates the website's existing one (matched on website + organization).</summary>
    Task UpsertAsync(CrawlConfiguration configuration, CancellationToken ct = default);
}

/// <summary>DG-ON-002: run progress, cancellation polling, history and stale-job recovery for crawl_jobs / crawl_pages.</summary>
public interface ICrawlRunRepository
{
    /// <summary>Current persisted status of a job (null when it does not exist for the organization). Used to detect cancellation mid-run.</summary>
    Task<int?> GetStatusAsync(Guid organizationId, Guid jobId, CancellationToken ct = default);

    /// <summary>
    /// Clears pages and counters of a job that is being (re)started so a recovered job never double-counts.
    /// GAP-15: one transaction, only while <paramref name="leaseOwner"/> owns the job; the pages' crawl-time child rows are deleted
    /// first so foreign keys never block it. Returns false (nothing changed) when the lease is no longer held.
    /// </summary>
    Task<bool> ResetRunAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, CancellationToken ct = default);

    /// <summary>
    /// Writes the job-level counters and refreshes the worker heartbeat. GAP-15: this is also the lease renewal
    /// (<paramref name="leaseSeconds"/> from now); returns false when <paramref name="leaseOwner"/> no longer owns the job.
    /// </summary>
    Task<bool> UpdateProgressAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, int leaseSeconds,
        int discovered, int queued, int crawled, int skipped, int failed, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>
    /// DG-CRAWL-XXX: writes the dedupe / plan-limit metrics and the stop reason of a run (tenant-scoped).
    /// GAP-15: only while <paramref name="leaseOwner"/> owns the job (null skips the guard).
    /// </summary>
    Task SaveRunMetricsAsync(Guid organizationId, Guid jobId, Guid? leaseOwner, CrawlRunMetrics metrics, CancellationToken ct = default);

    /// <summary>Job with counters and the number of findings linked to it; null when not found for the organization.</summary>
    Task<CrawlJobRow?> GetDetailAsync(Guid organizationId, Guid jobId, CancellationToken ct = default);

    Task<(IReadOnlyList<CrawlJobRow> Items, long TotalCount)> ListPagedAsync(Guid organizationId, Guid websiteId, int page, int pageSize,
        CancellationToken ct = default);

    /// <summary>
    /// Moves Running jobs with no heartbeat since <paramref name="staleBefore"/> back to Pending. Returns rows affected.
    /// GAP-15: no longer used by the crawl runner (its leased claim reclaims expired jobs itself); kept for compatibility.
    /// </summary>
    Task<int> RequeueStaleRunningAsync(DateTimeOffset staleBefore, CancellationToken ct = default);
}
