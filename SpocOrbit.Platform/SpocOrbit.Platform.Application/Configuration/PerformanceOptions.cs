namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>DG-ON-012 tunables, bound from the "Analysis:Performance" section (every default works without any setting). Plain singleton, same pattern as
/// <see cref="StructuredDataOptions"/>. The PageSpeed API key is a secret: set it with user-secrets or the <c>Analysis__Performance__ApiKey</c> environment
/// variable, never in appsettings. Without a key the provider reports "not configured" and no measurement is fabricated.</summary>
public sealed class PerformanceOptions
{
    public const string SectionName = "Analysis:Performance";

    /// <summary>Gate for the background worker (the API still accepts and queues audits when it is off).</summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    /// <summary>A claimed audit older than this is considered abandoned (worker crash) and is claimed again.</summary>
    public int LeaseSeconds { get; set; } = 900;

    /// <summary>Total attempts for an audit whose processing fails with an unexpected error before it is marked Failed.</summary>
    public int MaxAttempts { get; set; } = 3;

    // ---- provider (PageSpeed Insights) ----
    public string BaseUrl { get; set; } = "https://www.googleapis.com/pagespeedonline/v5/runPagespeed";
    public string? ApiKey { get; set; }
    public int ProviderTimeoutSeconds { get; set; } = 90;

    /// <summary>Extra attempts for one page and device after a timeout, provider error or rate limit.</summary>
    public int ProviderRetries { get; set; } = 2;

    /// <summary>Pause before retrying after the provider reported a quota or rate limit.</summary>
    public int RateLimitBackoffSeconds { get; set; } = 20;

    /// <summary>Pause between provider calls so one audit does not burn the quota.</summary>
    public int DelayBetweenCallsMs { get; set; } = 1000;

    // ---- audit scope ----
    public int MaxPagesPerAudit { get; set; } = 50;
    public int TargetBatchSize { get; set; } = 10;

    /// <summary>A measurement older than this is reported as stale.</summary>
    public int StaleAfterDays { get; set; } = 7;

    // ---- AI guidance ----
    public int ExplainCredits { get; set; } = 1;
    public int MaxAiOutputChars { get; set; } = 8_000;
}
