using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCurrentPlan;

/// <summary>Returns the plan currently in effect for the caller's active organization.</summary>
public class GetCurrentPlanRequest : IRequest<ApiResponse<CurrentPlanResponse>>
{
}
