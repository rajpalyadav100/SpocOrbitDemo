using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapComparison;

/// <summary>BE-ON-008: sitemap versus crawl comparison of one audit. Crawl-based counts are null (state Unavailable) when the audit has no crawl data.</summary>
public class GetSitemapComparisonRequest : IRequest<ApiResponse<SitemapComparisonDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
}
