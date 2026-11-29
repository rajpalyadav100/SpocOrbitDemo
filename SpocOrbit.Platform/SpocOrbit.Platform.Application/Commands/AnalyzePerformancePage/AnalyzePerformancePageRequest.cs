using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.AnalyzePerformancePage;

/// <summary>DG-ON-012.F1.7: queues a performance audit of one selected page.</summary>
public class AnalyzePerformancePageRequest : IRequest<ApiResponse<PerformanceAuditDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
    public List<string>? Devices { get; set; }
}
