using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCrawlConfiguration;

/// <summary>DG-ON-002: effective crawl configuration for a website, with server limits, sources and policy.</summary>
public class GetCrawlConfigurationRequest : IRequest<ApiResponse<CrawlConfigurationDto>>
{
    public Guid WebsiteId { get; set; }
}
