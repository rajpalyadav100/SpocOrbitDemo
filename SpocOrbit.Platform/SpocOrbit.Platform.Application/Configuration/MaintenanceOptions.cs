namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>
/// FE-MNT-001 / BE-MNT-001: planned maintenance window (section "Maintenance"), read through <c>IOptionsMonitor</c> so it can
/// be switched on or off without a restart. Off by default. Only reported by GET /api/v1/system/status for now; the 503
/// middleware and the "we're back" notifier from the FE-MNT-001 contract are not built yet.
/// </summary>
public sealed class MaintenanceOptions
{
    public const string SectionName = "Maintenance";

    public bool Enabled { get; set; }

    public DateTimeOffset? StartsAtUtc { get; set; }

    public DateTimeOffset? EndsAtUtc { get; set; }

    /// <summary>IANA time zone the schedule is shown in, e.g. "Asia/Kolkata".</summary>
    public string? TimeZone { get; set; }

    public string? Message { get; set; }
}
