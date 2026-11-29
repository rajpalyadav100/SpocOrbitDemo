using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Commands.StartPerformanceAudit;

/// <summary>DG-ON-012.F1.2: queues a performance audit of the website's eligible crawled pages (or the selected pages) on Mobile and/or Desktop. Idempotent while an audit is queued or running.</summary>
public class StartPerformanceAuditRequest : IRequest<ApiResponse<PerformanceAuditDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? CrawlJobId { get; set; }
    public List<Guid>? PageIds { get; set; }
    public List<string>? Devices { get; set; }
    /// <summary>Frontend shorthand: Mobile, Desktop or Both (used when <see cref="Devices"/> is empty).</summary>
    public string? Device { get; set; }
    /// <summary>Frontend shorthand: measure this one page only (used when <see cref="PageIds"/> is empty).</summary>
    public Guid? PageId { get; set; }
}
