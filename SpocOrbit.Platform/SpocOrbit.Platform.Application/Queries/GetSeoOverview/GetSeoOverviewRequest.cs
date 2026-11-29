using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Seo;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetSeoOverview;

/// <summary>DG-ON-001-BE: On-Page SEO overview for one website. Organization comes from the JWT, never the request.</summary>
public class GetSeoOverviewRequest : IRequest<ApiResponse<SeoOverviewDto>>
{
    public Guid WebsiteId { get; set; }

    /// <summary>Optional crawl to report on; defaults to the newest completed crawl.</summary>
    public Guid? CrawlJobId { get; set; }
}
