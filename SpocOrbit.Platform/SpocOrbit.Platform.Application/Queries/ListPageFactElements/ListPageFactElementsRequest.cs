using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListPageFactElements;

/// <summary>DG-ON-003 API 6: paged extracted elements (headings, images, links, structured data, response headers) with source pages.</summary>
public class ListPageFactElementsRequest : IRequest<ApiResponse<PagedResult<PageFactElementDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
