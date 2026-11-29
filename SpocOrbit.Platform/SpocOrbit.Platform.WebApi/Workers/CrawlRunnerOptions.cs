namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>Configuration for the crawl runner worker (bound from "Crawler:Runner").</summary>
public sealed class CrawlRunnerOptions
{
    public const string SectionName = "Crawler:Runner";

    public bool Enabled { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 10;
}
