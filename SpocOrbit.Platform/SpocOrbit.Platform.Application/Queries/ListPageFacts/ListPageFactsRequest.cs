using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListPageFacts;

/// <summary>DG-ON-003 API 4: paged, searchable, filterable and sortable extracted pages.</summary>
public class ListPageFactsRequest : IRequest<ApiResponse<PagedResult<PageFactListItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Type { get; set; }
    public string? Issues { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
