using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.GetSitemap;

/// <summary>BE-ON-008: detail of one discovered sitemap file of an audit (download evidence, counts, parent, discovery source). 404 for another audit's or tenant's sitemap.</summary>
public class GetSitemapRequest : IRequest<ApiResponse<SitemapDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public Guid SitemapId { get; set; }
}
