using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>BE-FIX-002: the only code that moves a problem into or out of workflow <c>Resolved</c>. The database enforces the
/// same rule (a finding needs a resolution row backed by a passed run of the same problem).</summary>
public interface IProblemResolutionService
{
    /// <summary>Records a run's result. A pass resolves the problem (and clears its review mark); a failed re-check of an
    /// already-resolved problem reopens it; an inconclusive result changes nothing. Safe to call twice.</summary>
    Task<ResolutionEffect> ApplyRunResultAsync(VerificationRunRow run, string outcome, string? reason, string? message,
        string afterSnapshotJson, string? cacheHint, CancellationToken ct = default);

    /// <summary>A status endpoint was asked for <c>Resolved</c>: records <c>ResolutionAttemptRejected</c> and throws
    /// <see cref="Domain.Exceptions.VerificationRequiredException"/> (HTTP 409 <c>FIX.VERIFICATION_REQUIRED</c>).</summary>
    Task RejectDirectResolveAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId, CancellationToken ct = default);
}
