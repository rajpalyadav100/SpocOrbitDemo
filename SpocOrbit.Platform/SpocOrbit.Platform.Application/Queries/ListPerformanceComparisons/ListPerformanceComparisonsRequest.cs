using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceComparisons;

/// <summary>DG-ON-012.F2.6: the page's stored before/after comparisons, newest first.</summary>
public class ListPerformanceComparisonsRequest : IRequest<ApiResponse<IReadOnlyList<PerformanceComparisonDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
}
