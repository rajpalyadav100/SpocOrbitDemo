using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapSummary;

/// <summary>BE-ON-008: sitemap dashboard totals of one audit (crawl job): file counts, URL counts by status, crawl matches, processing status and last processed time.</summary>
public class GetSitemapSummaryRequest : IRequest<ApiResponse<SitemapSummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
}
