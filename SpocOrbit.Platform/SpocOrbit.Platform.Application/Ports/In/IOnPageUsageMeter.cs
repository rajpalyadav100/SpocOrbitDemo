using SpocOrbit.Platform.Application.Models.Billing;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// GAP-14: single On-Page usage meter over the existing entitlement engine (<c>usage_counters</c> + <c>usage_events</c>).
/// Limits live in <c>plan_features</c>; for On-Page codes a missing plan row means "not included" (D2).
/// </summary>
public interface IOnPageUsageMeter
{
    /// <summary>Throws <c>EntitlementException</c> (402) when the plan does not include the feature or <paramref name="increment"/> would exceed its limit.</summary>
    Task EnsureAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default);

    /// <summary>Records consumption (a negative <paramref name="delta"/> compensates an earlier record). Not used for live-count codes.</summary>
    Task RecordAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default);

    /// <summary>On-Page usage per metered feature with its period and next reset.</summary>
    Task<OnPageUsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default);
}
