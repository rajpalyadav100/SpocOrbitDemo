using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.UpdateTechnicalFindingStatus;

/// <summary>GAP-24: sets the GAP-18 unified issue status (Open, InReview, Accepted, Ignored, Fixed) of a technical SEO finding (rule) across the website,
/// or the IgnoredThisRun overlay for this audit only. Resolved is not accepted; it only follows a passed verification.</summary>
public class UpdateTechnicalFindingStatusRequest : IRequest<ApiResponse<OnPageIssueStatusUpdateDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public Guid FindingId { get; set; }
    public string Status { get; set; } = string.Empty;
}
