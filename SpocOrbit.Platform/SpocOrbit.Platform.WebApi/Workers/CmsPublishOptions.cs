namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// BE-ON-015 CMS publishing worker settings (section "Cms:Worker"). Defaults apply when the section is absent; no secrets live here.
/// The feature itself is switched with "Cms:Enabled" (CmsOptions); this flag only hosts the worker.
/// </summary>
public sealed class CmsPublishOptions
{
    public const string SectionName = "Cms:Worker";

    /// <summary>Hosts the worker at all (registered in Startup unless explicitly set to false).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 10;

    /// <summary>A claimed change whose worker disappears is reclaimed after this lease.</summary>
    public int LeaseSeconds { get; set; } = 120;

    /// <summary>Changes published per iteration.</summary>
    public int BatchSize { get; set; } = 5;
}
