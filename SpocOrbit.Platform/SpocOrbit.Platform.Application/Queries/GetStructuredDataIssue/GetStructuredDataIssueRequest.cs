using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataIssue;

/// <summary>BE-ON-009: one structured data issue (rule and schema type) with evidence, affected pages, versions and history.</summary>
public class GetStructuredDataIssueRequest : IRequest<ApiResponse<StructuredDataIssueDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
}
