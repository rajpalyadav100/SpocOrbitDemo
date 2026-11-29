namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>BE-ON-010 tunables, bound from the "Analysis:Cannibalization" section (every default works without any setting). Plain singleton, same
/// pattern as <see cref="ContentAnalysisOptions"/>. None of these is a ranking rule; they only decide which results are worth reviewing.</summary>
public sealed class CannibalizationOptions
{
    public const string SectionName = "Analysis:Cannibalization";

    /// <summary>Gate for the background worker (the API still accepts and queues runs when it is off).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>A claimed run older than this is considered abandoned (worker crash) and is claimed again.</summary>
    public int LeaseSeconds { get; set; } = 600;

    /// <summary>Transient failures re-queue the run until this many attempts were made; then it is marked Failed.</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Safety cap on active mappings analyzed per run.</summary>
    public int MaxMappings { get; set; } = 5000;

    /// <summary>Safety cap on crawled pages of the audit read for content signals.</summary>
    public int MaxPages { get; set; } = 5000;

    /// <summary>Safety cap on candidates persisted per run.</summary>
    public int MaxCandidates { get; set; } = 1000;

    /// <summary>Safety cap on pages compared per keyword (pairwise comparison is quadratic).</summary>
    public int MaxPagesPerKeyword { get; set; } = 10;

    /// <summary>Pages with fewer main-content words are not compared for content overlap.</summary>
    public int MinWordsForSimilarity { get; set; } = 50;

    /// <summary>Content similarity (0-1) at or above which pages are reported as having substantial overlap.</summary>
    public double ContentSimilarityThreshold { get; set; } = 0.5;

    /// <summary>Signal score at or above which a candidate is Medium impact.</summary>
    public int MediumImpactScore { get; set; } = 3;

    /// <summary>Signal score at or above which a candidate is High impact.</summary>
    public int HighImpactScore { get; set; } = 5;
}
