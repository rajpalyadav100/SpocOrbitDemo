using FluentValidation;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardSeoHealth;

/// <summary>BE-DASH-001: shape checks (range, timezone, paging). Tenant and website ownership are enforced by the service.</summary>
public sealed class GetDashboardSeoHealthRequestValidator : AbstractValidator<GetDashboardSeoHealthRequest>
{
    public GetDashboardSeoHealthRequestValidator()
    {
        DashboardFilterRules.Apply(this);
    }
}
