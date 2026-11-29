using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapIssue;

/// <summary>BE-ON-008: detail of one sitemap issue (rule) of an audit: severity, affected URLs, sitemap, XML error or comparison evidence, recommendation, audit run and detection dates.</summary>
public class GetSitemapIssueRequest : IRequest<ApiResponse<SitemapIssueDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public Guid IssueId { get; set; }
}
