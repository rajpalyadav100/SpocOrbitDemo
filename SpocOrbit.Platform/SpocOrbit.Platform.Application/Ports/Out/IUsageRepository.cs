namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Persistence for usage counters (summary) and the append-only usage audit log.</summary>
public interface IUsageRepository
{
    /// <summary>Current counter value for an org/feature/period, or 0 when none exists.</summary>
    Task<long> GetUsedAsync(Guid organizationId, string featureCode, DateTimeOffset periodStart, CancellationToken ct = default);

    /// <summary>Atomically add <paramref name="delta"/> to the counter (upsert); safe under concurrency.</summary>
    Task IncrementAsync(Guid organizationId, string featureCode, DateTimeOffset periodStart, DateTimeOffset periodEnd, long delta, CancellationToken ct = default);

    /// <summary>Append an immutable audit event.</summary>
    Task AddEventAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId, string? note, CancellationToken ct = default);
}
