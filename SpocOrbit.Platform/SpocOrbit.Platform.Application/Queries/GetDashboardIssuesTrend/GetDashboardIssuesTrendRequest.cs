using MediatR;
using SpocOrbit.Platform.Application.Dashboard;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardIssuesTrend;

/// <summary>BE-DASH-001: date-bucketed issue counts with explicit series. The organization comes only from the current user.</summary>
public sealed class GetDashboardIssuesTrendRequest : DashboardFilterRequest, IRequest<ApiResponse<IssuesTrendDto>>
{
}
