using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixItemStatus;

/// <summary>DG-ON-012.F2.2: changes a checklist item's implementation status (Pending, InProgress, Completed, Blocked, Deferred) and records it in history.</summary>
public class UpdatePerformanceFixItemStatusRequest : IRequest<ApiResponse<FixPlanItemDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PlanId { get; set; }
    public Guid ItemId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Notes { get; set; }
}
