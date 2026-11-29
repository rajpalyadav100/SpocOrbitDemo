using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.ListSitemaps;

/// <summary>BE-ON-008: discovered sitemap files of an audit with search, type, validation-status and discovery-source filters, sorting and paging (all server-side).</summary>
public class ListSitemapsRequest : IRequest<ApiResponse<PagedResult<SitemapDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string? Search { get; set; }
    public string? Type { get; set; }
    public string? Status { get; set; }
    public string? Discovery { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
