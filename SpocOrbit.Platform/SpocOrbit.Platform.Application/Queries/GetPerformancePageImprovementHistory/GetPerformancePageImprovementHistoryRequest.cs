using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformancePageImprovementHistory;

/// <summary>DG-ON-012.F2.7: the page's improvement timeline (audits, issues, recommendations, plan and checklist changes, re-audits, comparisons).</summary>
public class GetPerformancePageImprovementHistoryRequest : IRequest<ApiResponse<IReadOnlyList<PerformanceTimelineEventDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
}
