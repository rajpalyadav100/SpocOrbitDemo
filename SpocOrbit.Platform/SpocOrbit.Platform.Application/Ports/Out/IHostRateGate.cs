namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// GAP-15: per-host request pacing shared by every crawl runner process. Not tenant data: a target host is paced across all
/// organizations on purpose, so the limit holds no matter how many runners or jobs hit the same host.
/// GAP-25: also used by backlink, discovery and link/image validation fetches (one budget per host), and cleaned up by the maintenance worker.
/// </summary>
public interface IHostRateGate
{
    /// <summary>
    /// Atomically reserves the next free request slot for <paramref name="hostKey"/> (slots are <paramref name="interval"/> apart)
    /// and returns how long the caller must wait before sending its request (zero when the slot is now).
    /// </summary>
    Task<TimeSpan> ReserveAsync(string hostKey, TimeSpan interval, CancellationToken ct = default);

    /// <summary>
    /// GAP-25: deletes host slots whose next free slot is older than <paramref name="olderThan"/> (database time), at most
    /// <paramref name="batchSize"/> rows per statement, and returns how many rows were deleted. Idempotent; safe to run from several instances.
    /// </summary>
    Task<int> DeleteStaleAsync(TimeSpan olderThan, int batchSize, CancellationToken ct = default);
}
