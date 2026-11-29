namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>Configuration for the weekly crawl scheduler worker (bound from "Crawler:Scheduler").</summary>
public sealed class CrawlSchedulerOptions
{
    public const string SectionName = "Crawler:Scheduler";

    /// <summary>Master switch. Disable on instances that shouldn't run the scheduler.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How often the worker looks for due schedules.</summary>
    public int PollIntervalSeconds { get; set; } = 60;
}
