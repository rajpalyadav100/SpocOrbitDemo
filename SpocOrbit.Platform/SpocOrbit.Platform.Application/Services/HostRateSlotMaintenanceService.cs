using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// GAP-25: removes stale rows of the shared per-host pacing table through <see cref="IHostRateGate"/>. A host whose slot is older than the
/// retention has not been fetched for that long, so its row carries no pacing state; it is re-created on the next fetch.
/// </summary>
public sealed class HostRateSlotMaintenanceService : IHostRateSlotMaintenanceService
{
    /// <summary>Shortest retention accepted, so a misconfiguration can never delete slots that are still pacing a host.</summary>
    public static readonly TimeSpan MinRetention = TimeSpan.FromHours(1);

    private readonly IHostRateGate _gate;

    public HostRateSlotMaintenanceService(IHostRateGate gate) => _gate = gate;

    /// <inheritdoc />
    public Task<int> PurgeStaleSlotsAsync(TimeSpan retention, int batchSize, CancellationToken ct = default) =>
        _gate.DeleteStaleAsync(retention < MinRetention ? MinRetention : retention, Math.Clamp(batchSize, 1, 5000), ct);
}
