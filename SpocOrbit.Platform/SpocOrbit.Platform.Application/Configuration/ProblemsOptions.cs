namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>Hard limits of the Problem Dashboard (BE-PROB-001). Not configurable: they are part of the API
/// contract (validators reject anything above them).</summary>
public static class ProblemLimits
{
    public const int MaxPageSize = 100;
    public const int MaxOffset = 10_000;
    public const int CountCap = 10_000;
    public const int MaxWebsiteFilter = 50;
    public const int MaxRuleFilter = 20;
    public const int MinSearchLength = 2;
    public const int MaxSearchLength = 100;
}

/// <summary>Tunables bound from the "Problems" config section (every default works without any setting).</summary>
public sealed class ProblemsOptions
{
    public const string SectionName = "Problems";

    /// <summary>How long a summary stays cached per organization + filter set. Classification evicts early.</summary>
    public int SummaryCacheSeconds { get; set; } = 60;

    /// <summary>Command timeout for problem queries; exceeding it returns 503 SERVICE_BUSY.</summary>
    public int StatementTimeoutSeconds { get; set; } = 5;

    /// <summary>A problem whose page keeps not being re-checked stays "NotRechecked" for this many crawls,
    /// then leaves the current set.</summary>
    public int NotRecheckedMaxCrawls { get; set; } = 4;

    /// <summary>Crawls shown in a problem's detail history.</summary>
    public int HistoryCrawls { get; set; } = 5;

    /// <summary>Problem queries slower than this are logged (query tag + duration only, never parameters).</summary>
    public int SlowQueryThresholdMs { get; set; } = 500;
}
