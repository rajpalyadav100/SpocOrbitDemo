using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Billing;

/// <summary>A configurable subscription plan. Limits are stored as <see cref="PlanFeature"/> rows.</summary>
public sealed class Plan : AuditableEntity
{
    public PlanCode Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal MonthlyPrice { get; set; }
    public string Currency { get; set; } = "USD";
    public bool IsActive { get; set; } = true;
}
