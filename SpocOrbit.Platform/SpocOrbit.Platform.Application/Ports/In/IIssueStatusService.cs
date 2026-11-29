using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// GAP-18: the single issue status workflow. Implemented by the audit history (Issue Lifecycle) service; every module status endpoint delegates here.
/// </summary>
public interface IIssueStatusService
{
    /// <summary>
    /// Sets the unified status (Open, InReview, Accepted, Ignored, Fixed) on the lifecycle state of the target issues, records an event per real change
    /// with the actor, and mirrors it into <c>seo_findings.status</c> without touching Resolved findings. Organization and website scoped.
    /// </summary>
    Task<IssueStatusChangeDto> SetIssueStatusAsync(Guid organizationId, Guid userId, Guid websiteId, IssueStatusTarget target, string status,
        CancellationToken ct = default);
}
