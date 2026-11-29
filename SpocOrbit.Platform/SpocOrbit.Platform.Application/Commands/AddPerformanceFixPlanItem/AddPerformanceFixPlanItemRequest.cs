using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.AddPerformanceFixPlanItem;

/// <summary>DG-ON-012.F2.2: adds a checklist item to a fix plan, from a recommendation of the plan's page or as a manual item.</summary>
public class AddPerformanceFixPlanItemRequest : IRequest<ApiResponse<FixPlanItemDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PlanId { get; set; }
    public Guid? RecommendationId { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? MetricCode { get; set; }
    public string? Priority { get; set; }
    public string? Effort { get; set; }
    public string? Instructions { get; set; }
    public Guid? AssignedUserId { get; set; }
    public string? Notes { get; set; }
}
