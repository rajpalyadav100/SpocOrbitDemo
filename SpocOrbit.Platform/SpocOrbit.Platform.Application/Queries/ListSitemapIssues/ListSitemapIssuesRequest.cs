using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;

namespace SpocOrbit.Platform.Application.Queries.ListSitemapIssues;

/// <summary>BE-ON-008: one row per SM rule of an audit snapshot with affected-URL count, example evidence and recommendation; search, severity and rule filters, sorting and paging are server-side.</summary>
public class ListSitemapIssuesRequest : IRequest<ApiResponse<PagedResult<SitemapIssueDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string? Search { get; set; }
    public string? Severity { get; set; }
    public string? RuleCode { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
