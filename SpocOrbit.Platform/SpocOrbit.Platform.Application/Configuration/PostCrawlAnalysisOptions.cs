namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>DG-ON-XXX: tunables for the automatic post-crawl analyses ("Analysis:PostCrawl"). Every default works without any setting.</summary>
public sealed class PostCrawlAnalysisOptions
{
    public const string SectionName = "Analysis:PostCrawl";

    /// <summary>Gate for the background worker. When off, completed crawls still record a post-crawl run, which waits until it is on.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Idle poll of the worker when nothing is due.</summary>
    public int PollIntervalSeconds { get; set; } = 10;

    /// <summary>A claimed run older than this is considered abandoned (worker crash) and is claimed again.</summary>
    public int LeaseSeconds { get; set; } = 300;

    /// <summary>How often a run re-checks whether the queued analyses have finished before generating recommendations.</summary>
    public int WaitPollSeconds { get; set; } = 30;

    /// <summary>Recommendations are generated after at most this long, even if some analyses are still queued or running.</summary>
    public int MaxWaitMinutes { get; set; } = 120;

    /// <summary>A run that keeps failing for infrastructure reasons is given up after this many attempts.</summary>
    public int MaxAttempts { get; set; } = 10;
}
