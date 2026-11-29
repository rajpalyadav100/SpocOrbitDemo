using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixPlanItem;

/// <summary>DG-ON-012.F2.2: edits a checklist item (title, description, priority, effort, guidance, assignee, notes).</summary>
public class UpdatePerformanceFixPlanItemRequest : IRequest<ApiResponse<FixPlanItemDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PlanId { get; set; }
    public Guid ItemId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Priority { get; set; }
    public string? Effort { get; set; }
    public string? Instructions { get; set; }
    public Guid? AssignedUserId { get; set; }
    public string? Notes { get; set; }
}
