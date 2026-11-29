using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.GetIssueHistory;

/// <summary>DG-ON-013 F1.7: the lifecycle and review-status transitions of one issue, newest first.</summary>
public class GetIssueHistoryRequest : IRequest<ApiResponse<IReadOnlyList<IssueLifecycleEventDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid FindingId { get; set; }
}
