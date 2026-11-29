using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Queries.GetTechnicalSummary;

/// <summary>DG-ON-004: Technical SEO dashboard summary (also serves <c>audits/{crawlJobId}/summary</c>). Without a crawl job id the
/// website's latest evaluation is used.</summary>
public class GetTechnicalSummaryRequest : IRequest<ApiResponse<TechnicalSummaryDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? CrawlJobId { get; set; }
}
