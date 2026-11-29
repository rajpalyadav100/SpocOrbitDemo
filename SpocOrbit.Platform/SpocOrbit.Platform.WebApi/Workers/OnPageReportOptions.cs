namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-014 On-Page report generation worker settings (section "OnPageReports:Worker"). Defaults apply when the section is absent; no secrets live here.
/// </summary>
public sealed class OnPageReportOptions
{
    public const string SectionName = "OnPageReports:Worker";

    /// <summary>Hosts the worker at all (registered in Startup unless explicitly set to false).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 10;

    /// <summary>A claimed report whose worker disappears is reclaimed after this lease.</summary>
    public int LeaseSeconds { get; set; } = 300;

    /// <summary>Reports generated per iteration.</summary>
    public int BatchSize { get; set; } = 3;
}
