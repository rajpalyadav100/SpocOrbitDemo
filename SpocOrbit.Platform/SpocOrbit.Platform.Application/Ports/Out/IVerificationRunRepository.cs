using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Verification;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>BE-FIX-002 persistence for <c>verification_runs</c> (the run table doubles as the work queue). Every query that
/// takes an organization id filters on it; the worker-only claim methods are system-scoped.</summary>
public interface IVerificationRunRepository
{
    Task<VerificationRunRow?> GetByIdAsync(Guid organizationId, Guid runId, CancellationToken ct = default);

    Task<VerificationRunRow?> GetByIdempotencyKeyAsync(Guid organizationId, Guid userId, string key, CancellationToken ct = default);

    /// <summary>The Queued/Running run for this problem, if any (at most one exists — filtered unique index).</summary>
    Task<VerificationRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, string fingerprint, CancellationToken ct = default);

    /// <summary>Inserts the run and its <c>VerificationRequested</c> audit event together. Returns null when another request
    /// created an active run or used the same idempotency key first (the caller then re-reads).</summary>
    Task<VerificationRunRow?> TryCreateAsync(NewVerificationRun run, CancellationToken ct = default);

    Task<(IReadOnlyList<VerificationRunRow> Items, long TotalCount)> ListForProblemAsync(Guid organizationId, Guid websiteId,
        string fingerprint, PageRequest page, CancellationToken ct = default);

    Task<int> CountRequestsAsync(Guid organizationId, Guid? websiteId, DateTimeOffset since, CancellationToken ct = default);

    // ---- worker side ----

    /// <summary>Marks overdue runs Expired / TIMEOUT (and runs out of attempts) and writes their audit events. Returns the count.</summary>
    Task<int> ExpireOverdueAsync(DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Atomically claims one Queued run, or a Running run whose lease lapsed, and leases it (attempt + 1).</summary>
    Task<VerificationRunRow?> ClaimNextAsync(DateTimeOffset now, TimeSpan lease, CancellationToken ct = default);

    /// <summary>Sets the phase and extends the lease. False when the caller no longer owns the attempt.</summary>
    Task<bool> UpdatePhaseAsync(Guid runId, int attempt, string phase, TimeSpan lease, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Puts a run back in the queue after a transient failure (only while attempts remain).</summary>
    Task<bool> RequeueAsync(Guid runId, int attempt, CancellationToken ct = default);

    /// <summary>Finishes the run and applies its effect on the problem in one transaction. Idempotent: a second call for the
    /// same attempt, or a call for a final run, changes nothing and returns <see cref="ResolutionEffect.NotApplied"/>.</summary>
    Task<ResolutionEffect> CompleteAsync(RunCompletion completion, CancellationToken ct = default);
}
