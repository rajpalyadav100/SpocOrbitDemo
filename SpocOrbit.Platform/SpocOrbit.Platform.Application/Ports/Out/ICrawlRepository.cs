using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Domain.Entities.Crawling;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface ICrawlJobRepository
{
    Task AddAsync(CrawlJob job, CancellationToken ct = default);
    Task<CrawlJobRow?> GetAsync(Guid organizationId, Guid jobId, CancellationToken ct = default);
    Task<CrawlJobRow?> GetByIdempotencyKeyAsync(Guid websiteId, string idempotencyKey, CancellationToken ct = default);
    Task<CrawlJobRow?> GetActiveByWebsiteAsync(Guid websiteId, CancellationToken ct = default);
    Task<CrawlJobRow?> GetLatestByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    /// <summary>DG-ON-001-BE: newest Completed job for the website (by completed_at), tenant-scoped; null if none.</summary>
    Task<CrawlJobRow?> GetLatestCompletedByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<IReadOnlyList<CrawlJobRow>> ListByWebsiteAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default);
    /// <summary>
    /// Transitions status only if the row is still in <paramref name="expectedFrom"/> (optimistic). Returns rows affected.
    /// GAP-15: a runner passes its <paramref name="leaseOwner"/> so it only finishes a job it still owns; null (user actions) skips that guard.
    /// </summary>
    Task<int> TransitionStatusAsync(Guid jobId, int expectedFrom, int to, DateTimeOffset? startedAt, DateTimeOffset? completedAt, string? error,
        Guid? leaseOwner, CancellationToken ct = default);

    /// <summary>
    /// GAP-15: atomically claims one job (→ Running) under a new lease (UPDLOCK, READPAST): a Pending job, or a Running job whose lease
    /// expired. Jobs without a lease (claimed before GAP-15) count as expired <paramref name="staleMinutes"/> after their last heartbeat.
    /// The returned row carries the new <see cref="CrawlJobRow.LeaseOwner"/>. Null when nothing is claimable.
    /// </summary>
    Task<CrawlJobRow?> ClaimNextPendingAsync(DateTimeOffset startedAt, int leaseSeconds, int staleMinutes, CancellationToken ct = default);

    /// <summary>Writes the crawled-page count. GAP-15: only while <paramref name="leaseOwner"/> still owns the job (null skips the guard).</summary>
    Task SetPagesCrawledAsync(Guid jobId, int pagesCrawled, Guid? leaseOwner, CancellationToken ct = default);
}

public interface ICrawlScheduleRepository
{
    Task<CrawlScheduleRow?> GetByWebsiteAsync(Guid websiteId, CancellationToken ct = default);
    Task UpsertAsync(CrawlSchedule schedule, CancellationToken ct = default);

    /// <summary>Enabled, non-manual schedules whose next run is due (next_run_at &lt;= now).</summary>
    Task<IReadOnlyList<CrawlScheduleRow>> ListDueAsync(DateTimeOffset now, int limit, CancellationToken ct = default);

    /// <summary>
    /// Atomically advances a schedule's next run only if it still equals <paramref name="observedNextRun"/>.
    /// Returns rows affected (1 = this worker claimed it, 0 = another worker already did).
    /// </summary>
    Task<int> TryClaimDueAsync(Guid scheduleId, DateTimeOffset observedNextRun, DateTimeOffset newNextRun, DateTimeOffset lastRun, CancellationToken ct = default);
}

public interface ICrawlPageRepository
{
    /// <summary>
    /// Inserts the page. DG-CRAWL-XXX: returns false (instead of throwing) when the job already has a page with the same
    /// <see cref="CrawlPage.UrlKey"/>, so a concurrent or recovered run never creates a second row for one page.
    /// GAP-15: also returns false (nothing written) when <paramref name="leaseOwner"/> no longer owns the job; null skips that guard.
    /// </summary>
    Task<bool> AddAsync(CrawlPage page, Guid? leaseOwner, CancellationToken ct = default);
    Task<int> CountByJobAsync(Guid crawlJobId, CancellationToken ct = default);
}
