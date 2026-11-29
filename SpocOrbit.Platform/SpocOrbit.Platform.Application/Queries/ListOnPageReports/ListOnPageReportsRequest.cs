using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Core;

namespace SpocOrbit.Platform.Application.Queries.ListOnPageReports;

/// <summary>DG-ON-014 F1.8: server-side searched, filtered, sorted and paged report history.</summary>
public class ListOnPageReportsRequest : IRequest<ApiResponse<PagedResult<OnPageReportDto>>>
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public Guid? WebsiteId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? ReportType { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
}
