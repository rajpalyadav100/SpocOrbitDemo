using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlanHistory;

/// <summary>DG-ON-012.F2.4: the append-only implementation history of a fix plan, newest first.</summary>
public class GetPerformanceFixPlanHistoryRequest : IRequest<ApiResponse<PagedResult<FixPlanHistoryDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid PlanId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
