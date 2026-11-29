using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.GetContentIssueEvidence;

/// <summary>DG-ON-006: evidence and short matched content excerpts of one content issue (similarity issues include both pages' excerpts).</summary>
public class GetContentIssueEvidenceRequest : IRequest<ApiResponse<ContentEvidenceDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
}
