using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceFixPlans;

/// <summary>DG-ON-012.F2.1: the website's fix plans with checklist progress, optionally for one page or status.</summary>
public class ListPerformanceFixPlansRequest : IRequest<ApiResponse<PagedResult<FixPlanListItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid? PageId { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
