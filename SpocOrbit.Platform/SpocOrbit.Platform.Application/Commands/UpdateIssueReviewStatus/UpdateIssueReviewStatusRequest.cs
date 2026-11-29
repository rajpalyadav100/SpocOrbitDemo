using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.UpdateIssueReviewStatus;

/// <summary>DG-ON-013 F1.6 / GAP-18: sets the unified issue status (Open, InReview, Accepted, Ignored, Fixed; legacy None = Open) for an issue. The automatic
/// lifecycle classification is not changed; the status is mirrored to the finding so every tab and report agrees.</summary>
public class UpdateIssueReviewStatusRequest : IRequest<ApiResponse<IssueLifecycleItemDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid FindingId { get; set; }
    public string ReviewStatus { get; set; } = "";
}
