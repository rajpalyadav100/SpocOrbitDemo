using FluentValidation;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardSummary;

/// <summary>BE-DASH-001: shape checks (range, timezone, paging). Tenant and website ownership are enforced by the service.</summary>
public sealed class GetDashboardSummaryRequestValidator : AbstractValidator<GetDashboardSummaryRequest>
{
    public GetDashboardSummaryRequestValidator()
    {
        DashboardFilterRules.Apply(this);
    }
}
