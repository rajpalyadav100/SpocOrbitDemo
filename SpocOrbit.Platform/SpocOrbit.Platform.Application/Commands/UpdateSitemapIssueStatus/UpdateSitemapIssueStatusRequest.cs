using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.UpdateSitemapIssueStatus;

/// <summary>GAP-24: sets the GAP-18 unified issue status (Open, InReview, Accepted, Ignored, Fixed) of a sitemap issue (rule) across the website,
/// or the IgnoredThisRun overlay for this audit only. Resolved is not accepted; it only follows a passed verification.</summary>
public class UpdateSitemapIssueStatusRequest : IRequest<ApiResponse<OnPageIssueStatusUpdateDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public Guid IssueId { get; set; }
    public string Status { get; set; } = string.Empty;
}
