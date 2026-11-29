namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>BE-FIX-002 tunables, bound from the "Verification" section (every default works without any setting).
/// Plain singleton, same pattern as <see cref="AccessibilityOptions"/>.</summary>
public sealed class VerificationOptions
{
    public const string SectionName = "Verification";

    /// <summary>Gate for the background runner (the API still accepts and queues runs when it is off).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 3;

    /// <summary>How long a claimed run is protected from other workers before it can be claimed again.</summary>
    public int LeaseSeconds { get; set; } = 120;

    public int MaxAttempts { get; set; } = 3;

    /// <summary>A run still not final this long after it was requested becomes Expired / TIMEOUT.</summary>
    public int ExpirySeconds { get; set; } = 180;

    public int MaxRequestsPerWebsitePerHour { get; set; } = 30;
    public int MaxRequestsPerOrganizationPerDay { get; set; } = 300;
}
