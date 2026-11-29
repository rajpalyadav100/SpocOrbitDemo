using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// DG-ON-XXX: runs the website's selected On-Page analyses automatically after every completed crawl (manual or scheduled), in order:
/// the analyses first, then rule-based Recommendations once they have finished. Background-only; no ICurrentUser.
/// </summary>
public interface IPostCrawlAnalysisService
{
    /// <summary>
    /// Records a post-crawl run for a just-completed crawl job using the website's selected modules. Idempotent per job.
    /// GAP-33: returns true when the job has a post-crawl run (created now or already there); that run then takes the job's audit snapshot
    /// once the analyses finished, so the caller must not take it. False when the website selected no modules.
    /// </summary>
    Task<bool> ScheduleAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Claims and advances one due post-crawl run; returns 1 when a run was handled, 0 when nothing was due.</summary>
    Task<int> ProcessNextAsync(CancellationToken ct = default);
}

/// <summary>
/// DG-ON-XXX: starts one module's existing run for a crawl (queues it, or evaluates it when the module is synchronous) and reports the
/// outcome. Never throws for a module that declines or fails; only cancellation propagates.
/// </summary>
public interface IPostCrawlModuleStarter
{
    Task<PostCrawlModuleOutcome> StartAsync(string module, PostCrawlTarget target, CancellationToken ct = default);
}
