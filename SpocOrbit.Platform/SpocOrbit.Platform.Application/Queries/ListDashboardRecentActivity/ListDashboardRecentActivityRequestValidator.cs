using FluentValidation;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.ListDashboardRecentActivity;

/// <summary>BE-DASH-001: shape checks (range, timezone, paging). Tenant and website ownership are enforced by the service.</summary>
public sealed class ListDashboardRecentActivityRequestValidator : AbstractValidator<ListDashboardRecentActivityRequest>
{
    public ListDashboardRecentActivityRequestValidator()
    {
        DashboardFilterRules.Apply(this);
        RuleFor(x => x.Limit).InclusiveBetween(1, DashboardLimits.MaxActivityItems);
    }
}
