using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Crawling;

/// <summary>
/// Valid crawl-job status transitions. Terminal states (Completed/Failed/Cancelled) are final.
/// Pending → Running | Cancelled; Running → Completed | Failed | Cancelled.
/// </summary>
public static class CrawlStateMachine
{
    private static readonly IReadOnlyDictionary<CrawlJobStatus, CrawlJobStatus[]> Allowed =
        new Dictionary<CrawlJobStatus, CrawlJobStatus[]>
        {
            [CrawlJobStatus.Pending] = new[] { CrawlJobStatus.Running, CrawlJobStatus.Cancelled },
            [CrawlJobStatus.Running] = new[] { CrawlJobStatus.Completed, CrawlJobStatus.Failed, CrawlJobStatus.Cancelled },
            [CrawlJobStatus.Completed] = System.Array.Empty<CrawlJobStatus>(),
            [CrawlJobStatus.Failed] = System.Array.Empty<CrawlJobStatus>(),
            [CrawlJobStatus.Cancelled] = System.Array.Empty<CrawlJobStatus>()
        };

    public static bool IsTerminal(CrawlJobStatus status) =>
        status is CrawlJobStatus.Completed or CrawlJobStatus.Failed or CrawlJobStatus.Cancelled;

    public static bool CanTransition(CrawlJobStatus from, CrawlJobStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);
}
