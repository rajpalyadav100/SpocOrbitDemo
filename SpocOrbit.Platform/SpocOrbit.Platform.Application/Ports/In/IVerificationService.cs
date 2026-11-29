using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>BE-FIX-002: asynchronous fix verification. A request creates a queued run (idempotent); the background runner
/// re-checks the rule and <see cref="IProblemResolutionService"/> applies the result. Replaces the synchronous v1 service.</summary>
public interface IVerificationService
{
    /// <summary>Validation order: problem in the organization (404) → rule supported (422) → entitlement (402) → website and page
    /// allowed (422) → idempotency (replay / 422 reuse) → active run (returned with <c>AlreadyRunning</c>) → quotas (429).</summary>
    Task<VerificationRequestResultDto> RequestAsync(Guid organizationId, Guid userId, ProblemSource source, Guid findingId,
        string? idempotencyKey, CancellationToken ct = default);

    Task<VerificationRunDto> GetRunAsync(Guid organizationId, Guid runId, CancellationToken ct = default);

    Task<PagedResult<VerificationRunDto>> ListHistoryAsync(Guid organizationId, ProblemSource source, Guid findingId,
        PageRequest page, CancellationToken ct = default);

    Task<VerificationSupportDto> GetSupportAsync(Guid organizationId, ProblemSource source, Guid findingId, CancellationToken ct = default);
}
