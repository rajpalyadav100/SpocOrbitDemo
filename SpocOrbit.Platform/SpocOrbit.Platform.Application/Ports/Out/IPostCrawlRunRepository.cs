using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-XXX: persistence for crawl_post_runs (one automatic post-crawl run per completed crawl job).</summary>
public interface IPostCrawlRunRepository
{
    /// <summary>Inserts the run; false when the crawl job already has one (unique per job), so scheduling is idempotent.</summary>
    Task<bool> TryCreateAsync(PostCrawlRunRow run, CancellationToken ct = default);

    /// <summary>
    /// Atomically claims one due run (Pending and due, or Running with an expired lease) and marks it Running until
    /// <paramref name="leaseUntil"/>. Null when nothing is due. Uses UPDLOCK, READPAST so workers never claim the same run.
    /// </summary>
    Task<PostCrawlRunRow?> ClaimNextDueAsync(DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken ct = default);

    /// <summary>Writes the run's progress and releases the lease. <paramref name="completedAt"/> is set for a finished run.</summary>
    Task SaveAsync(Guid id, string stage, string status, string? resultsJson, int attemptCount, DateTimeOffset nextAttemptAt,
        DateTimeOffset? completedAt, CancellationToken ct = default);

    /// <summary>Queued or running Metadata, Content, Links &amp; Images, Sitemap and Structured Data runs of the crawl job (tenant-scoped).</summary>
    Task<int> CountActiveModuleRunsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>DG-ON-018: the crawl job's post-crawl run (tenant-scoped); null when the job has none.</summary>
    Task<PostCrawlRunRow?> GetByJobAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default);
}
