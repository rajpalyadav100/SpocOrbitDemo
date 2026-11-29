using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.ListContentIssuePages;

/// <summary>DG-ON-006: paged affected pages (with evidence) of one content issue.</summary>
public class ListContentIssuePagesRequest : IRequest<ApiResponse<PagedResult<ContentAffectedPageDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
