using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceAudit;

/// <summary>DG-ON-012.F1.7: status and per page/device provider results of a performance audit.</summary>
public class GetPerformanceAuditRequest : IRequest<ApiResponse<PerformanceAuditDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid AuditId { get; set; }
}
