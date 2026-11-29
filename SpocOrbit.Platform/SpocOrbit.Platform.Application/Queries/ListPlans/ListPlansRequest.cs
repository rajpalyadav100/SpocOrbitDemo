using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListPlans;

/// <summary>Lists the active, configurable plan catalog with feature limits.</summary>
public class ListPlansRequest : IRequest<ApiResponse<IReadOnlyList<PlanSummary>>>
{
}
