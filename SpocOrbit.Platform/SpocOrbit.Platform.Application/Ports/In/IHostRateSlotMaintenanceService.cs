namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// GAP-25: housekeeping of the shared per-host pacing table (crawl_host_rate_slots). Not tenant data, so it is not organization scoped.
/// </summary>
public interface IHostRateSlotMaintenanceService
{
    /// <summary>
    /// Deletes host slots whose next free slot is older than <paramref name="retention"/> and returns how many were deleted.
    /// <paramref name="retention"/> is raised to at least one hour and <paramref name="batchSize"/> clamped to 1..5000.
    /// </summary>
    Task<int> PurgeStaleSlotsAsync(TimeSpan retention, int batchSize, CancellationToken ct = default);
}
