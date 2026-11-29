using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.GetContentIssue;

/// <summary>DG-ON-006: Action Detail data of one content issue (rule) of an audit: summary, example, recommendation and history.</summary>
public class GetContentIssueRequest : IRequest<ApiResponse<ContentIssueDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
}
