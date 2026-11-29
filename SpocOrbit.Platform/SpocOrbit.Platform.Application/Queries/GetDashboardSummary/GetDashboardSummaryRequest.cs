using MediatR;
using SpocOrbit.Platform.Application.Dashboard;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardSummary;

/// <summary>BE-DASH-001: the four top cards (websites monitored, open problems, weekly scans, current plan). The organization comes only from the current user.</summary>
public sealed class GetDashboardSummaryRequest : DashboardFilterRequest, IRequest<ApiResponse<DashboardSummaryDto>>
{
}
