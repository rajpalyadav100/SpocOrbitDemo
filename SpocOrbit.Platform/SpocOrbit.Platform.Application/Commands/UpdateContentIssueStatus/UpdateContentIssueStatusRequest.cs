using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Commands.UpdateContentIssueStatus;

/// <summary>DG-ON-006 / GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed) of a content issue (rule) across its persisted findings.
/// GAP-34: IgnoredThisRun ignores the rule for this audit only (GAP-10 overlay). Resolved is not accepted; it only follows a passed verification.</summary>
public class UpdateContentIssueStatusRequest : IRequest<ApiResponse<ContentStatusUpdateDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
    public string Status { get; set; } = string.Empty;
}
