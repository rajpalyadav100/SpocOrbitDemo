using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceCoreWebVitals;

/// <summary>DG-ON-012.F1.7: Core Web Vitals screen data: LCP, INP and CLS cards and trends, filterable by audit, page, device, Lab/Field and date range. Lab and Field are never merged; missing data is reported as unavailable.</summary>
public class GetPerformanceCoreWebVitalsRequest : IRequest<ApiResponse<PerformanceCwvDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
    /// <summary>Crawl page id.</summary>
    public Guid? PageId { get; set; }
    public string? Device { get; set; }
    public string? MeasurementType { get; set; }
    public DateTimeOffset? DateFrom { get; set; }
    public DateTimeOffset? DateTo { get; set; }
}
