using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlan;

/// <summary>DG-ON-012.F2.1: one fix plan with its checklist and progress.</summary>
public class GetPerformanceFixPlanRequest : IRequest<ApiResponse<FixPlanDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PlanId { get; set; }
}
