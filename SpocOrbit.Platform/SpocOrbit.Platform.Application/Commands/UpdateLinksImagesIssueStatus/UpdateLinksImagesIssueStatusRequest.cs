using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;

namespace SpocOrbit.Platform.Application.Commands.UpdateLinksImagesIssueStatus;

/// <summary>DG-ON-007 / GAP-10 / GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed) of a link/image issue (rule) across the website,
/// or the IgnoredThisRun overlay for this audit only. Resolved is not accepted; it only follows a passed verification.</summary>
public class UpdateLinksImagesIssueStatusRequest : IRequest<ApiResponse<LinksImagesStatusUpdateDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
    public string Status { get; set; } = string.Empty;
}
