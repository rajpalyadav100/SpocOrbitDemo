using MediatR;
using SpocOrbit.Platform.Application.Dashboard;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.ListDashboardWebsites;

/// <summary>BE-DASH-001: a bounded page of website summaries. The organization comes only from the current user.</summary>
public sealed class ListDashboardWebsitesRequest : DashboardFilterRequest, IRequest<ApiResponse<DashboardWebsitesDto>>
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
