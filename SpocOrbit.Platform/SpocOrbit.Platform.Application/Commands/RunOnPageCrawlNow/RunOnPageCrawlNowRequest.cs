using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RunOnPageCrawlNow;

/// <summary>
/// DG-ON-017: Run Crawl Now from the Settings page. Queues a crawl with the saved settings through the existing job pipeline
/// (never synchronously); an already active crawl for the website is returned instead of creating another.
/// </summary>
public class RunOnPageCrawlNowRequest : IRequest<ApiResponse<RunCrawlNowDto>>
{
    public Guid WebsiteId { get; set; }
}
