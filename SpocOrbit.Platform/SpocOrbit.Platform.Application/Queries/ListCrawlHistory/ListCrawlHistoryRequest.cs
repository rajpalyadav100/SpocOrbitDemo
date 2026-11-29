using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListCrawlHistory;

/// <summary>DG-ON-002: paged crawl history for a website (the un-paged ListCrawlJobs keeps its existing contract).</summary>
public class ListCrawlHistoryRequest : IRequest<ApiResponse<PagedResult<CrawlHistoryItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
