using MediatR;
using SpocOrbit.Platform.Application.Dashboard;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.ListDashboardRecentActivity;

/// <summary>BE-DASH-001: bounded newest-first activity. The organization comes only from the current user.</summary>
public sealed class ListDashboardRecentActivityRequest : DashboardFilterRequest, IRequest<ApiResponse<RecentActivityDto>>
{
    public int Limit { get; set; } = 10;
}
