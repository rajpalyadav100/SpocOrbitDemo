using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CancelCrawlJob;

public class CancelCrawlJobRequest : IRequest<ApiResponse<CrawlJobDto>>
{
    public Guid JobId { get; set; }
}
