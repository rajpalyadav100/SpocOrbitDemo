using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.ListContentPages;

/// <summary>DG-ON-006: server-side paged analyzed pages of an audit with search, status/page-type/issue-state filters and sorting.</summary>
public class ListContentPagesRequest : IRequest<ApiResponse<PagedResult<ContentPageDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? PageType { get; set; }
    public string? IssueState { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
