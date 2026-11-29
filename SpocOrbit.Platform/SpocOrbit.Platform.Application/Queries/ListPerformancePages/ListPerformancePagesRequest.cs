using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Queries.ListPerformancePages;

/// <summary>DG-ON-012.F1.8: page-wise performance list with search, device, source, Lab/Field, rating and metric filters, a date range, sorting by score or measurement date and server-side paging.</summary>
public class ListPerformancePagesRequest : IRequest<ApiResponse<PagedResult<PerformancePageListItemDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid? AuditId { get; set; }
    public string? Search { get; set; }
    public string? Device { get; set; }
    public string? Source { get; set; }
    public string? MeasurementType { get; set; }
    public string? Rating { get; set; }
    public string? Metric { get; set; }
    public DateTimeOffset? DateFrom { get; set; }
    public DateTimeOffset? DateTo { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
