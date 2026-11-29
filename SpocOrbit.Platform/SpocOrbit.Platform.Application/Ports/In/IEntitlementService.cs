using SpocOrbit.Platform.Application.Models.Billing;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// Server-side entitlement enforcement + usage recording (DG-BILL-002). All checks are enforced
/// here regardless of the caller, so limits hold even if the frontend is bypassed.
/// </summary>
public interface IEntitlementService
{
    /// <summary>True when the feature is present and enabled on the org's current plan.</summary>
    Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default);

    /// <summary>
    /// Throws <c>EntitlementException</c> (→ HTTP 402) when the feature is disabled or when
    /// current usage + <paramref name="increment"/> would exceed the plan limit. No-op when the
    /// feature is unlimited or not metered.
    /// </summary>
    Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default);

    /// <summary>Records usage (audit event + counter maintenance for metered features).</summary>
    Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default);

    /// <summary>Current usage and remaining quota per metered feature (for the UI).</summary>
    Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default);
}
