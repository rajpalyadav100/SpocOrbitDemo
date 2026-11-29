namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>DG-ON-007 tunables, bound from the "Analysis:LinksImages" section (every default works without any setting). Plain singleton, same pattern as
/// <see cref="ContentAnalysisOptions"/>. Rule thresholds live here and rule definitions are versioned in the code-defined catalog, so a threshold can be
/// tuned without changing the engine; changing a rule's meaning bumps the catalog version.</summary>
public sealed class LinksImagesOptions
{
    public const string SectionName = "Analysis:LinksImages";

    /// <summary>Gate for the background worker (the API still accepts and queues runs when it is off).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>A claimed run older than this is considered abandoned (worker crash) and is claimed again. Progress updates renew the lease.</summary>
    public int LeaseSeconds { get; set; } = 600;

    // ---- bounds ----
    public int MaxPages { get; set; } = 5_000;
    public int MaxLinksPerAudit { get; set; } = 200_000;
    public int MaxImagesPerAudit { get; set; } = 100_000;

    /// <summary>Upper bound of distinct URLs (links and images) validated over HTTP in one run; the rest stay "NotChecked".</summary>
    public int MaxValidationsPerRun { get; set; } = 5_000;

    /// <summary>Upper bound of distinct EXTERNAL link targets requested in one run (through the same SSRF-guarded, rate-limited fetcher, after the internal targets). 0 disables external checks; the rest stay "NotChecked".</summary>
    public int MaxExternalValidationsPerRun { get; set; } = 200;

    /// <summary>Affected occurrences kept per rule in the stored snapshot (the real total is always kept).</summary>
    public int MaxAffectedPerRule { get; set; } = 2_000;

    /// <summary>Affected occurrences returned by the issue detail endpoint.</summary>
    public int DetailAffectedLimit { get; set; } = 50;

    // ---- validation (background processing) ----
    public int MaxConcurrency { get; set; } = 4;
    public double RequestsPerHostSecond { get; set; } = 5;

    /// <summary>Redirect hops followed while validating one link. Every hop is re-validated by the SSRF-guarded fetcher; longer chains stop here.</summary>
    public int MaxRedirectHops { get; set; } = 5;

    /// <summary>Transient failures (timeout, network, 408/429/5xx) are retried this many times with exponential backoff.</summary>
    public int MaxRetries { get; set; } = 2;

    public int RetryBackoffMilliseconds { get; set; } = 500;

    /// <summary>Response bytes read per probe. Non-HTML responses (images) are not downloaded; only their headers and, for GAP-29, at most
    /// <see cref="ImageHeaderMaxBytes"/> leading bytes are read.</summary>
    public long ProbeMaxBytes { get; set; } = 4_096;

    /// <summary>GAP-29: leading bytes of each image read (in the same validation request) to parse its natural dimensions for IMG-003. Clamped to 64 KB; 0 disables.</summary>
    public int ImageHeaderMaxBytes { get; set; } = 65_536;

    /// <summary>GAP-29: total image-header bytes read in one run. Once used up, the remaining images are validated from headers only (no dimensions). 0 disables.</summary>
    public long MaxImageHeaderBytesPerRun { get; set; } = 64L * 1024 * 1024;

    /// <summary>When true, links on sub-domains of the website host (and of allowed domains) are internal.</summary>
    public bool AllowSubdomains { get; set; } = true;

    // ---- rule thresholds ----
    /// <summary>LINK-004: a page with at least one but fewer than this many distinct incoming internal-linking pages has low internal links.</summary>
    public int LowIncomingLinkThreshold { get; set; } = 2;

    /// <summary>LINK-005: a link whose redirect chain has more than this many hops is an excessive chain.</summary>
    public int ExcessiveRedirectHops { get; set; } = 1;

    /// <summary>IMG-002: images larger than this many bytes exceed the payload guidance.</summary>
    public long LargeImageBytes { get; set; } = 500 * 1024;

    /// <summary>IMG-003: natural dimensions more than this multiple of the displayed width/height attributes are non-optimal.</summary>
    public double OversizedDimensionRatio { get; set; } = 2.0;

    /// <summary>IMG-001: alt text equal to one of these (case-insensitive) is not descriptive.</summary>
    public string[] GenericAltTexts { get; set; } =
        { "image", "img", "photo", "picture", "graphic", "banner", "untitled", "placeholder", "spacer", "icon", "logo image" };
}
