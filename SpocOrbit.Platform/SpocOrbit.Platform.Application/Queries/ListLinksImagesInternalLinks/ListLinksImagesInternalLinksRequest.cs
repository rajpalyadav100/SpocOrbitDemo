using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesInternalLinks;

/// <summary>DG-ON-007: link occurrences of an audit with source/target URL and anchor search, link type, HTTP status and redirect filters, incoming/outgoing counts, sorting and paging (server-side).</summary>
public class ListLinksImagesInternalLinksRequest : IRequest<ApiResponse<PagedResult<LinksImagesLinkDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public string? LinkType { get; set; }
    public string? Status { get; set; }
    public bool? Redirecting { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
