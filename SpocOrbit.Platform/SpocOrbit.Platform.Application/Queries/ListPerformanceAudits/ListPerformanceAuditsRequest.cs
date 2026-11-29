using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceAudits;

/// <summary>DG-ON-012.F1.7: the website's performance audits, newest first, for the audit run selector.</summary>
public class ListPerformanceAuditsRequest : IRequest<ApiResponse<IReadOnlyList<PerformanceAuditDto>>>
{
    public Guid WebsiteId { get; set; }
}
