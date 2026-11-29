namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// The core weekly-scheduler use-case (DG-CRAWL-002): find due schedules and create idempotent
/// crawl jobs, advancing each schedule's next run. Invoked by the background worker on a timer,
/// but self-contained so it can be unit-tested without a host.
/// </summary>
public interface ICrawlSchedulerService
{
    /// <summary>Processes all currently-due schedules. Returns the number of jobs created.</summary>
    Task<int> RunDueSchedulesAsync(CancellationToken ct = default);
}
