using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListCrawlJobs;

public class ListCrawlJobsRequest : IRequest<ApiResponse<IReadOnlyList<CrawlJobDto>>>
{
    public Guid WebsiteId { get; set; }
}
