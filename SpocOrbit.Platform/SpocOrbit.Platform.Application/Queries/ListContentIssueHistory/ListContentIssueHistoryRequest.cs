using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Queries.ListContentIssueHistory;

/// <summary>DG-ON-006: the issue's per-audit history (affected pages and status for the latest analyzed audits).</summary>
public class ListContentIssueHistoryRequest : IRequest<ApiResponse<IReadOnlyList<ContentIssueHistoryDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
    public Guid IssueId { get; set; }
}
