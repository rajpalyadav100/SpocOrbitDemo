using FluentValidation;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardCapabilities;

/// <summary>BE-DASH-001: shape checks (range, timezone, paging). Tenant and website ownership are enforced by the service.</summary>
public sealed class GetDashboardCapabilitiesRequestValidator : AbstractValidator<GetDashboardCapabilitiesRequest>
{
    public GetDashboardCapabilitiesRequestValidator()
    {
        DashboardFilterRules.Apply(this);
    }
}
