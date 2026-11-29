using FluentValidation;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.ListDashboardWebsites;

/// <summary>BE-DASH-001: shape checks (range, timezone, paging). Tenant and website ownership are enforced by the service.</summary>
public sealed class ListDashboardWebsitesRequestValidator : AbstractValidator<ListDashboardWebsitesRequest>
{
    public ListDashboardWebsitesRequestValidator()
    {
        DashboardFilterRules.Apply(this);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, DashboardLimits.MaxPageSize);
    }
}
