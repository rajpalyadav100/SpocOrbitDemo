using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.CreatePerformanceFixPlan;

/// <summary>DG-ON-012.F2.1: creates a page-specific fix plan (baseline audit, optional target score) with the selected recommendations as checklist items.</summary>
public class CreatePerformanceFixPlanRequest : IRequest<ApiResponse<FixPlanDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal? TargetScore { get; set; }
    public Guid? BaselineAuditId { get; set; }
    public List<Guid>? RecommendationIds { get; set; }
}
