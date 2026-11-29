using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Queries.GetMetadataIssue;

/// <summary>DG-ON-005: Action Detail data of one issue (rule) of an audit: summary, example/evidence, recommendation and history.</summary>
public class GetMetadataIssueRequest : IRequest<ApiResponse<MetadataIssueDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
}
