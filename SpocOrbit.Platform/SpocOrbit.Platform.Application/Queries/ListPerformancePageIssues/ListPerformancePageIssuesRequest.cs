using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformancePageIssues;

/// <summary>DG-ON-012.F1.7: performance issues of one page, each with related metric, severity, evidence and source; "Detected" issues are kept apart from estimated "Opportunity" items.</summary>
public class ListPerformancePageIssuesRequest : IRequest<ApiResponse<PagedResult<PerformanceIssueDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
    public Guid? AuditId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
