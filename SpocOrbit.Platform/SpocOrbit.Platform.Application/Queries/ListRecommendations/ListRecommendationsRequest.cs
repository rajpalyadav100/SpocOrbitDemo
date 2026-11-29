using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendations;

/// <summary>BE-ON-011.2: server-side paged, filtered and sorted recommendation list for one website. Each item carries the actions the caller may take.</summary>
public class ListRecommendationsRequest : IRequest<ApiResponse<PagedResult<RecommendationListItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
    public string? Search { get; set; }
    public string? Type { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public string? Source { get; set; }
    public DateTimeOffset? DateFrom { get; set; }
    public DateTimeOffset? DateTo { get; set; }
    /// <summary>GAP-31: only recommendations carrying this tag (case-insensitive exact match).</summary>
    public string? Tag { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
