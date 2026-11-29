using SpocOrbit.Platform.Application.Models.Billing;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// Plan catalog use-cases (DG-BILL-001). The catalog is data-driven: plans, feature codes and
/// numeric limits come from the database so they are configurable without code changes.
/// </summary>
public interface IPlanService
{
    Task<IReadOnlyList<PlanSummary>> ListPlansAsync(CancellationToken ct = default);

    /// <summary>The plan currently in effect for the organization (falls back to Free).</summary>
    Task<CurrentPlanResponse> GetCurrentPlanAsync(Guid organizationId, CancellationToken ct = default);

    /// <summary>
    /// The numeric limit for a feature under the organization's current plan, or null when the
    /// feature is unlimited/absent. Other feature modules call this to enforce entitlements.
    /// </summary>
    Task<long?> GetFeatureLimitAsync(Guid organizationId, string featureCode, CancellationToken ct = default);
}
