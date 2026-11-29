using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Queries.GetLinksImagesIssue;

/// <summary>DG-ON-007: Action Detail of one link/image issue (rule) of an audit: summary, rule version, affected pages with evidence, HTTP/redirect/image information, recommendation, audit context and history.</summary>
public class GetLinksImagesIssueRequest : IRequest<ApiResponse<LinksImagesIssueDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
}
