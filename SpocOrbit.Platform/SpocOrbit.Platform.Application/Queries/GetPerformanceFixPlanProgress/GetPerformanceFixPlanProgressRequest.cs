using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlanProgress;

/// <summary>DG-ON-012.F2.8: checklist counters, completion percentage, baseline and latest scores, comparable metric improvements and remaining issues.</summary>
public class GetPerformanceFixPlanProgressRequest : IRequest<ApiResponse<FixPlanProgressDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PlanId { get; set; }
}
