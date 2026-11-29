namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>BE-ON-009 tunables, bound from the "Analysis:StructuredData" section (every default works without any setting). Plain singleton, same pattern as
/// <see cref="LinksImagesOptions"/>. Parser limits protect against oversized or deeply nested markup; the validator definitions are versioned in code.</summary>
public sealed class StructuredDataOptions
{
    public const string SectionName = "Analysis:StructuredData";

    /// <summary>Gate for the background worker (the API still accepts and queues runs when it is off).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>A claimed run older than this is considered abandoned (worker crash) and is claimed again.</summary>
    public int LeaseSeconds { get; set; } = 600;

    /// <summary>Total attempts for a run whose processing fails with a transient (unexpected) error before it is marked Failed.</summary>
    public int MaxAttempts { get; set; } = 3;

    // ---- parser limits ----
    public int MaxPages { get; set; } = 20_000;
    public int MaxPayloadChars { get; set; } = 20_000;
    public int MaxBlocksPerPage { get; set; } = 50;
    public int MaxEntitiesPerPage { get; set; } = 200;
    public int MaxDepth { get; set; } = 8;
    public int MaxProperties { get; set; } = 500;
    public int ParseTimeoutMs { get; set; } = 2_000;

    // ---- snapshot / read bounds ----
    public int MaxAffectedPerRule { get; set; } = 2_000;
    public int DetailAffectedLimit { get; set; } = 50;
    public int FactsBatchSize { get; set; } = 100;
}
