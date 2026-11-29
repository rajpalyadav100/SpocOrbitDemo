namespace SpocOrbit.Platform.WebApi.Workers;

/// <summary>
/// DG-ON-013 F2 audit maintenance worker settings (section "Audit:Maintenance"). The worker retries failed audit notification
/// deliveries and, only when <see cref="CleanupEnabled"/> is set, runs retention cleanup. Cleanup ships OFF so it can be validated
/// in staging first; no secrets live here.
/// </summary>
public sealed class AuditMaintenanceOptions
{
    public const string SectionName = "Audit:Maintenance";

    /// <summary>Hosts the worker at all (registered in Startup unless explicitly set to false).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Runs the retention cleanup of every policy that has auto cleanup enabled. Off by default.</summary>
    public bool CleanupEnabled { get; set; }

    public int PollIntervalSeconds { get; set; } = 300;

    /// <summary>Failed deliveries are retried after this wait, up to the service's attempt limit.</summary>
    public int DeliveryRetryWaitSeconds { get; set; } = 300;

    public int DeliveryBatchSize { get; set; } = 50;

    /// <summary>GAP-25: deletes stale rows of the shared per-host pacing table (crawl_host_rate_slots). Not tenant retention, so independent of <see cref="CleanupEnabled"/>.</summary>
    public bool HostRateSlotCleanupEnabled { get; set; } = true;

    /// <summary>GAP-25: a host slot whose next free slot is older than this is deleted (at least 1 hour).</summary>
    public int HostRateSlotRetentionHours { get; set; } = 24;

    /// <summary>GAP-25: the slot cleanup runs at most this often per instance (at least 5 minutes).</summary>
    public int HostRateSlotCleanupIntervalMinutes { get; set; } = 60;

    /// <summary>GAP-25: rows deleted per statement (clamped to 1..5000).</summary>
    public int HostRateSlotCleanupBatchSize { get; set; } = 1000;
}
