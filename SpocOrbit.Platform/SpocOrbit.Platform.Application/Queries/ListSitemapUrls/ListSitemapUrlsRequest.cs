using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.ListSitemapUrls;

/// <summary>BE-ON-008: URLs of one sitemap with URL search, validation-status, indexability, canonical-match and found-in-crawl filters, sorting and paging (all server-side).</summary>
public class ListSitemapUrlsRequest : IRequest<ApiResponse<PagedResult<SitemapUrlDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public Guid SitemapId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Indexability { get; set; }
    public string? CanonicalStatus { get; set; }
    public bool? FoundInCrawl { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
