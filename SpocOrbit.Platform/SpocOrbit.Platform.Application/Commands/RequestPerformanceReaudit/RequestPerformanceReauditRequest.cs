using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.RequestPerformanceReaudit;

/// <summary>DG-ON-012.F2.5: queues a new performance audit of the same page (same devices and provider as the baseline); the baseline is never overwritten.</summary>
public class RequestPerformanceReauditRequest : IRequest<ApiResponse<PerformanceAuditDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
    public Guid? FixPlanId { get; set; }
}
