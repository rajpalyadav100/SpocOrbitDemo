using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotIssues;

/// <summary>DG-ON-013 F1.3: the issues stored in one audit snapshot (paged; severity/category/search filters).</summary>
public class ListAuditSnapshotIssuesRequest : IRequest<ApiResponse<PagedResult<SnapshotIssueDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid SnapshotId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Severity { get; set; }
    public string? Category { get; set; }
    public string? Search { get; set; }
}
