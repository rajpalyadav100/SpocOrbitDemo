using SpocOrbit.Platform.Domain.Entities;

namespace SpocOrbit.Platform.Domain.Entities.Billing;

/// <summary>A single entitlement/limit for a plan, e.g. feature code "max_websites" = 5.</summary>
public sealed class PlanFeature : AuditableEntity
{
    public Guid PlanId { get; set; }
    public string FeatureCode { get; set; } = string.Empty;
    public long? NumericLimit { get; set; }
    public bool IsEnabled { get; set; } = true;
}
