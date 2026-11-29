namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>DG-ON-005 tunables, bound from the "Analysis:Metadata" section (every default works without any setting).
/// Plain singleton, same pattern as <see cref="VerificationOptions"/>. Length values are guidance only, never a ranking claim.</summary>
public sealed class MetadataAnalysisOptions
{
    public const string SectionName = "Analysis:Metadata";

    /// <summary>Gate for the background worker (the API still accepts and queues runs when it is off).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>A claimed run older than this is considered abandoned (worker crash) and is claimed again.</summary>
    public int LeaseSeconds { get; set; } = 600;

    public int TitleMinLength { get; set; } = 30;
    public int TitleMaxLength { get; set; } = 60;
    public int DescriptionMinLength { get; set; } = 120;
    public int DescriptionMaxLength { get; set; } = 160;
}
