using MediatR;
using SpocOrbit.Platform.Application.Dashboard;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardSeoHealth;

/// <summary>BE-DASH-001: the SEO health score (stored snapshot score) with a no-data state. The organization comes only from the current user.</summary>
public sealed class GetDashboardSeoHealthRequest : DashboardFilterRequest, IRequest<ApiResponse<SeoHealthDto>>
{
}
