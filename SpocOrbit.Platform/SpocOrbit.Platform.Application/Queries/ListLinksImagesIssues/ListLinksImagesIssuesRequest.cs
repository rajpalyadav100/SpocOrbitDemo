using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesIssues;

/// <summary>DG-ON-007: one row per LINK/IMG rule of an audit snapshot with evidence and recommendation; type (Link/Image/All), search, filters, sorting and paging are server-side.</summary>
public class ListLinksImagesIssuesRequest : IRequest<ApiResponse<PagedResult<LinksImagesIssueDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Type { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Severity { get; set; }
    public string? Category { get; set; }
    public string? RuleCode { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
