using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCrawlJob;

/// <summary>DG-ON-002: one crawl job with persisted counts, backend-calculated progress and elapsed time.</summary>
public class GetCrawlJobRequest : IRequest<ApiResponse<CrawlJobDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid JobId { get; set; }
}
