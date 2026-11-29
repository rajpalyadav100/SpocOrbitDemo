namespace SpocOrbit.Platform.Domain.Enum;

public enum CrawlPageStatus
{
    Pending = 0,
    Fetched = 1,
    Failed = 2,
    /// <summary>DG-ON-002: excluded by policy or limits (robots.txt, domain, network security, time/cancel); never a fetch failure.</summary>
    Skipped = 3
}
