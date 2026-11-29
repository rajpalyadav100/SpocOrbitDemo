using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapSource;

/// <summary>Design gap 7: the stored XML of one sitemap file of an audit, for the Source XML view and download. 404 for another audit's or tenant's sitemap.</summary>
public class GetSitemapSourceRequest : IRequest<ApiResponse<SitemapSourceDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public Guid SitemapId { get; set; }
}
