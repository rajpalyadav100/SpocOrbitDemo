using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixPlan;

/// <summary>DG-ON-012.F2.1: edits a fix plan's title, description, target score and status.</summary>
public class UpdatePerformanceFixPlanRequest : IRequest<ApiResponse<FixPlanDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PlanId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal? TargetScore { get; set; }
    public string? Status { get; set; }
}
