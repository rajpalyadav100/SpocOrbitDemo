namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>DG-LAUNCH-001: rate limiting thresholds (bound from the "RateLimiting" config section).
/// Two tiers: a generous global limit for ordinary API traffic, and a much stricter one for
/// expensive endpoints that do real external work per request (AI calls, live page re-fetches).</summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public bool Enabled { get; set; } = true;

    /// <summary>Requests allowed per client per window, for ordinary endpoints.</summary>
    public int GlobalPermitLimit { get; set; } = 120;

    public int GlobalWindowSeconds { get; set; } = 60;

    /// <summary>Requests allowed per client per window, for endpoints tagged with the "expensive"
    /// policy (AI generation, live page re-verification, etc.) — see EnableRateLimiting("expensive")
    /// on FixesController/VerificationController/SeoController.GenerateCopySuggestion.</summary>
    public int ExpensivePermitLimit { get; set; } = 10;

    public int ExpensiveWindowSeconds { get; set; } = 60;

    /// <summary>How many requests can queue once the limit is hit, before being rejected outright.</summary>
    public int QueueLimit { get; set; } = 0;
}
