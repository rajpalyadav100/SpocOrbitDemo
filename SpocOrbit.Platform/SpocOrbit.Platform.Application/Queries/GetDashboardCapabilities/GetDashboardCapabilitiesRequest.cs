using MediatR;
using SpocOrbit.Platform.Application.Dashboard;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardCapabilities;

/// <summary>BE-DASH-001: quick-action availability and disabled reasons. The organization comes only from the current user.</summary>
public sealed class GetDashboardCapabilitiesRequest : DashboardFilterRequest, IRequest<ApiResponse<DashboardCapabilitiesDto>>
{
}
