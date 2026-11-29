using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformancePageMetrics;

/// <summary>DG-ON-012.F1.7: metric history of one page (every stored measurement, newest first) with device, Lab/Field, metric and date range filters and server-side paging.</summary>
public class ListPerformancePageMetricsRequest : IRequest<ApiResponse<PagedResult<PerformanceMetricDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid PageId { get; set; }
    public Guid? AuditId { get; set; }
    public string? Device { get; set; }
    public string? MeasurementType { get; set; }
    public string? Metric { get; set; }
    public DateTimeOffset? DateFrom { get; set; }
    public DateTimeOffset? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
