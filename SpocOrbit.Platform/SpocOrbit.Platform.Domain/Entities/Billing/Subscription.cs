using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Domain.Entities.Billing;

/// <summary>An organization's current plan assignment and billing period.</summary>
public sealed class Subscription : AuditableEntity, ITenantOwned
{
    public Guid OrganizationId { get; set; }
    public Guid PlanId { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Trialing;
    public DateTimeOffset CurrentPeriodStart { get; set; }
    public DateTimeOffset CurrentPeriodEnd { get; set; }

    /// <summary>BILL-XXX: the owner asked to cancel; the paid plan stays effective until <see cref="CurrentPeriodEnd"/>.</summary>
    public bool CancelAtPeriodEnd { get; set; }
    public DateTimeOffset? CancelRequestedAt { get; set; }
    public Guid? CancelRequestedBy { get; set; }
    /// <summary>BILL-XXX: when the paid plan actually ended (moved to the fallback plan).</summary>
    public DateTimeOffset? CanceledAt { get; set; }
}
