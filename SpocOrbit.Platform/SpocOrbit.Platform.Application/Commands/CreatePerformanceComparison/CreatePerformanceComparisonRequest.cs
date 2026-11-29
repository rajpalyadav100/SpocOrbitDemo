using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.CreatePerformanceComparison;

/// <summary>DG-ON-012.F2.6: compares a finished re-audit with the baseline audit of the page (same device, Lab/Field type and provider only) and stores the result.</summary>
public class CreatePerformanceComparisonRequest : IRequest<ApiResponse<PerformanceComparisonDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
    public Guid ReauditId { get; set; }
    public Guid? BaselineAuditId { get; set; }
    public Guid? FixPlanId { get; set; }
}
