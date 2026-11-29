namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-013 F1.1/F1.5: creates the immutable snapshot of a successfully completed audit and records issue lifecycle transitions.</summary>
public interface IAuditSnapshotService
{
    /// <summary>Best-effort and idempotent: never throws, never creates a snapshot for a job that is not Completed, and a second call for the same job is a no-op.</summary>
    /// <param name="finishedModules">
    /// GAP-38: the post-crawl modules that finished for this job. Absent issues owned by any other module are not resolved and keep their
    /// state. Empty = no module finished; null = no filtering (legacy).
    /// </param>
    Task CreateForCompletedJobAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default,
        IReadOnlySet<string>? finishedModules = null);
}
