using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// BILL-XXX: the single rule for "is this subscription's paid plan still in effect". Used by <see cref="PlanService"/>
/// (and so by every entitlement check) and by <see cref="BillingService"/>, so access, preview and checkout agree.
/// Time-based, so access ends on time even when the expiry worker runs late.
/// </summary>
public static class SubscriptionLifecycle
{
    /// <summary>Canceled / Expired rows never grant their plan.</summary>
    public static bool IsTerminal(int status) =>
        (SubscriptionStatus)status is SubscriptionStatus.Canceled or SubscriptionStatus.Expired;

    /// <summary>True when the subscription no longer grants its plan: a terminal status, a cancellation whose period
    /// has ended, or (only when enforced by configuration) a paid period that lapsed beyond the grace time.</summary>
    public static bool HasEnded(SubscriptionRow subscription, bool isPaidPlan, DateTimeOffset now, SubscriptionLifecycleOptions options)
    {
        if (IsTerminal(subscription.Status))
            return true;
        if (!isPaidPlan)
            return false;
        if (subscription.CancelAtPeriodEnd)
            return now >= subscription.CurrentPeriodEnd;
        return options.EnforcesLapsedExpiry && now >= subscription.CurrentPeriodEnd + options.LapsedGrace;
    }

    /// <summary>The fallback plan is Free (existing product policy); every other plan is a paid plan.</summary>
    public static bool IsPaidPlan(PlanRow plan) => plan.Code != (int)PlanCode.Free;
}
