using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCrawlStatus;

public class GetCrawlStatusRequest : IRequest<ApiResponse<CrawlStatusDto>>
{
    public Guid WebsiteId { get; set; }
}
