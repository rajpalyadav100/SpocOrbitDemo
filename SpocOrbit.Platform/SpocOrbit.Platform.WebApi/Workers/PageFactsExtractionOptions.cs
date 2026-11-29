namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>Configuration for the page-facts extraction worker (bound from "Extraction:PageFacts"; defaults apply when absent).</summary>
public sealed class PageFactsExtractionOptions
{
    public const string SectionName = "Extraction:PageFacts";

    public bool Enabled { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 10;
    /// <summary>Pages claimed per iteration (bounded work).</summary>
    public int BatchSize { get; set; } = 25;
    /// <summary>A claim older than this is considered abandoned (worker crash) and re-claimed.</summary>
    public int LeaseSeconds { get; set; } = 300;
}
