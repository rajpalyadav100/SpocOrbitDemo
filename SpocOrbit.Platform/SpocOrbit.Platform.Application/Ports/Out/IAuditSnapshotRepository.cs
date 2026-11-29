using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>DG-ON-013 write side: immutable snapshots (+ their issue copy) and issue lifecycle persistence. Every statement filters organization_id.</summary>
public interface IAuditSnapshotRepository
{
    /// <summary>Creates the snapshot and copies the job's findings into it atomically. Returns null when the job already has a snapshot (idempotent).</summary>
    Task<Guid?> CreateSnapshotAsync(NewSnapshot snapshot, CancellationToken ct = default);

    Task<IReadOnlyList<LifecyclePresentIssue>> GetPresentIssuesAsync(Guid organizationId, Guid snapshotId, CancellationToken ct = default);

    /// <summary>Lifecycle states of the website whose fingerprint is part of the snapshot.</summary>
    Task<IReadOnlyList<LifecycleStateRow>> GetStatesForSnapshotAsync(Guid organizationId, Guid websiteId, Guid snapshotId, CancellationToken ct = default);

    /// <summary>Non-resolved states absent from the snapshot whose page was not skipped/failed in the job (so absence means "fixed").</summary>
    Task<IReadOnlyList<LifecycleStateRow>> GetResolvableAbsentStatesAsync(Guid organizationId, Guid websiteId, Guid snapshotId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Upserts each state and appends one lifecycle event per transition (de-duplicated per job and classification).</summary>
    Task SaveTransitionsAsync(Guid organizationId, IReadOnlyList<LifecycleTransition> transitions, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Moves last-detected forward for every issue present in the snapshot.</summary>
    Task TouchPresentAsync(Guid organizationId, Guid websiteId, Guid snapshotId, Guid crawlJobId, DateTimeOffset now, CancellationToken ct = default);
}
