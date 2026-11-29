using SpocOrbit.Platform.Application.Models.Billing;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Read access to the configurable plan catalog and an organization's subscription.</summary>
public interface IPlanRepository
{
    Task<IReadOnlyList<PlanRow>> ListActivePlansAsync(CancellationToken ct = default);

    /// <summary>All features for the given plans (used to build the catalog in one round-trip).</summary>
    Task<IReadOnlyList<PlanFeatureRow>> ListFeaturesAsync(IReadOnlyList<Guid> planIds, CancellationToken ct = default);

    Task<PlanRow?> GetByIdAsync(Guid planId, CancellationToken ct = default);
    Task<PlanRow?> GetByCodeAsync(int code, CancellationToken ct = default);

    Task<IReadOnlyList<PlanFeatureRow>> GetFeaturesForPlanAsync(Guid planId, CancellationToken ct = default);

    /// <summary>The organization's most recent subscription, or null if it has none.</summary>
    Task<SubscriptionRow?> GetActiveSubscriptionAsync(Guid organizationId, CancellationToken ct = default);
}
