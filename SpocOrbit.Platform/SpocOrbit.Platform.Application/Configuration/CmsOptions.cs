namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>
/// BE-ON-015: non-secret CMS change-application settings (section "Cms"). Defaults apply when the section is absent. No credentials live here:
/// CMS secrets are resolved by reference through <c>ISecretStore</c>.
/// </summary>
public sealed class CmsOptions
{
    public const string SectionName = "Cms";

    /// <summary>Independent feature switch. When false every CMS endpoint answers 403 and nothing is published.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Most changes in one preview, approval or apply request.</summary>
    public int MaxBatchSize { get; set; } = 20;

    /// <summary>A preview older than this must be refreshed before it can be approved.</summary>
    public int PreviewExpiryMinutes { get; set; } = 30;

    public int MaxTitleLength { get; set; } = 200;

    public int MaxMetaDescriptionLength { get; set; } = 320;

    /// <summary>Per CMS call timeout.</summary>
    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>Largest CMS response body read (bytes).</summary>
    public int MaxResponseBytes { get; set; } = 524288;

    /// <summary>Attempts the worker makes for transient failures that happen before anything was written.</summary>
    public int MaxAttempts { get; set; } = 3;
}
