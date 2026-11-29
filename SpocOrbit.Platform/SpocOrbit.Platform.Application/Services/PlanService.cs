using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

public sealed class PlanService : IPlanService
{
    private readonly IPlanRepository _plans;
    private readonly IClock _clock;
    private readonly BillingOptions _billing;

    public PlanService(IPlanRepository plans, IClock clock, BillingOptions billing)
    {
        _plans = plans;
        _clock = clock;
        _billing = billing;
    }

    public async Task<IReadOnlyList<PlanSummary>> ListPlansAsync(CancellationToken ct = default)
    {
        var plans = await _plans.ListActivePlansAsync(ct);
        if (plans.Count == 0)
        {
            return Array.Empty<PlanSummary>();
        }

        var features = await _plans.ListFeaturesAsync(plans.Select(p => p.Id).ToList(), ct);
        var byPlan = features.GroupBy(f => f.PlanId).ToDictionary(g => g.Key, g => (IReadOnlyList<PlanFeatureRow>)g.ToList());

        return plans
            .OrderBy(p => p.Code)
            .Select(p => ToSummary(p, byPlan.TryGetValue(p.Id, out var f) ? f : Array.Empty<PlanFeatureRow>()))
            .ToList();
    }

    /// <summary>The effective plan (BILL-XXX): the subscribed plan while it is in effect per <see cref="SubscriptionLifecycle"/>,
    /// otherwise the Free plan. Every entitlement check reads this, so features and limits follow the effective plan.</summary>
    public async Task<CurrentPlanResponse> GetCurrentPlanAsync(Guid organizationId, CancellationToken ct = default)
    {
        var subscription = await _plans.GetActiveSubscriptionAsync(organizationId, ct);
        var now = _clock.UtcNow;

        PlanRow? plan = subscription is not null
            ? await _plans.GetByIdAsync(subscription.PlanId, ct)
            : null;

        var ended = subscription is not null && plan is not null
                    && SubscriptionLifecycle.HasEnded(subscription, SubscriptionLifecycle.IsPaidPlan(plan), now, _billing.Subscription);
        if (ended)
        {
            plan = null;
        }

        // Fall back to the Free plan so every organization has a well-defined current plan.
        plan ??= await _plans.GetByCodeAsync((int)PlanCode.Free, ct)
                 ?? throw new NotFoundException("No plan catalog is configured.");

        var features = await _plans.GetFeaturesForPlanAsync(plan.Id, ct);
        string status;
        if (subscription is null)
            status = SubscriptionStatus.Active.ToString();
        else if (ended && !SubscriptionLifecycle.IsTerminal(subscription.Status))
            status = SubscriptionStatus.Expired.ToString(); // period over, worker has not moved the row yet
        else
            status = ((SubscriptionStatus)subscription.Status).ToString();

        // Cancellation fields only describe a paid plan that is still in effect.
        var paidInEffect = subscription is not null && !ended && SubscriptionLifecycle.IsPaidPlan(plan) && now < subscription.CurrentPeriodEnd;
        var scheduled = paidInEffect && subscription!.CancelAtPeriodEnd;

        return new CurrentPlanResponse(organizationId, ToSummary(plan, features), status, subscription?.CurrentPeriodEnd,
            CancelAtPeriodEnd: scheduled,
            CancelAt: scheduled ? subscription!.CurrentPeriodEnd : null,
            AccessUntil: paidInEffect ? subscription!.CurrentPeriodEnd : null,
            CancelRequestedAt: scheduled ? subscription!.CancelRequestedAt : null,
            CanCancel: paidInEffect && !scheduled,
            CanResume: scheduled);
    }

    public async Task<long?> GetFeatureLimitAsync(Guid organizationId, string featureCode, CancellationToken ct = default)
    {
        var current = await GetCurrentPlanAsync(organizationId, ct);
        var feature = current.Plan.Features.FirstOrDefault(f =>
            string.Equals(f.FeatureCode, featureCode, StringComparison.OrdinalIgnoreCase));
        return feature?.IsEnabled == true ? feature.NumericLimit : null;
    }

    private static PlanSummary ToSummary(PlanRow plan, IReadOnlyList<PlanFeatureRow> features) => new(
        plan.Id,
        ((PlanCode)plan.Code).ToString(),
        plan.Name,
        plan.MonthlyPrice,
        plan.Currency,
        plan.IsActive,
        features
            .OrderBy(f => f.FeatureCode)
            .Select(f => new PlanFeatureDto(f.FeatureCode, f.NumericLimit, f.IsEnabled))
            .ToList());
}
