using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceRecommendations;

/// <summary>DG-ON-012.F1.7: performance improvement recommendations with category, priority, status, metric, source and page filters and server-side paging.</summary>
public class ListPerformanceRecommendationsRequest : IRequest<ApiResponse<PagedResult<PerformanceRecommendationDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
    public Guid? PageId { get; set; }
    public string? Category { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public string? Metric { get; set; }
    public string? Source { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
