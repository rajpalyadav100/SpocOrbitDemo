using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCrawlPostRuns;

/// <summary>GAP-08: the automatic post-crawl analyses of one crawl job (per module: status, reason, finish time).</summary>
public class GetCrawlPostRunsRequest : IRequest<ApiResponse<CrawlPostRunsDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid JobId { get; set; }
}
