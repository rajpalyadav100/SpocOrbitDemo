using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Commands.UpdateStructuredDataIssueStatus;

/// <summary>BE-ON-009 / GAP-10 / GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed) of a structured data issue (rule) across the
/// website, or the IgnoredThisRun overlay for this audit only. Resolved is not accepted; it only follows a passed verification.</summary>
public class UpdateStructuredDataIssueStatusRequest : IRequest<ApiResponse<StructuredDataStatusUpdateDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
    public string Status { get; set; } = string.Empty;
}
