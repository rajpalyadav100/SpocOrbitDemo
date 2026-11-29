namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>
/// DG-CRAWL-XXX: why a crawl run stopped. Persisted as its name in crawl_jobs.stop_reason and returned as a string.
/// Reaching the plan page allowance is a normal completion, never a technical failure.
/// </summary>
public enum CrawlStopReason
{
    /// <summary>Every unique eligible URL was processed.</summary>
    Completed = 0,
    /// <summary>The effective plan's pages-per-website allowance was used up; remaining URLs were skipped by limit.</summary>
    PageLimitReached = 1,
    /// <summary>The configured time limit was reached.</summary>
    TimeLimit = 2,
    /// <summary>The user cancelled the job.</summary>
    Cancelled = 3,
    /// <summary>The run failed with a technical error.</summary>
    Failed = 4,
    /// <summary>
    /// The page cap from the website's crawl settings (or the server default) was reached while it was below the plan's
    /// allowance; remaining URLs were skipped by limit. Raising the setting, not upgrading, fetches more pages.
    /// </summary>
    ConfiguredLimitReached = 5
}
