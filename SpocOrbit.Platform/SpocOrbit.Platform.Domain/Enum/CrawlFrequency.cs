namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>How often a website's schedule runs. Values are persisted as ints in crawl_schedules.frequency: append only, never renumber.</summary>
public enum CrawlFrequency
{
    Manual = 0,
    Daily = 1,
    Weekly = 2,
    /// <summary>GAP-30: once a month on the schedule's day of month (1-28).</summary>
    Monthly = 3
}
