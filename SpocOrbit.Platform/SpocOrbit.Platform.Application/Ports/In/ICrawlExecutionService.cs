using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>Executes a claimed (Running) crawl job within resource limits (DG-CRAWL-003).</summary>
public interface ICrawlExecutionService
{
    /// <summary>Crawls the job's website, persists page results, and completes/fails the job.</summary>
    Task ExecuteAsync(CrawlJobRow job, CancellationToken ct = default);
}
