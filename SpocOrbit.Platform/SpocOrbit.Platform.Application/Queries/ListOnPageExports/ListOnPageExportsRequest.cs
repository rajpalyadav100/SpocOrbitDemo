using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Core;

namespace SpocOrbit.Platform.Application.Queries.ListOnPageExports;

/// <summary>DG-ON-014 F2.5/F2.8: server-side searched, filtered, sorted and paged export jobs / history.</summary>
public class ListOnPageExportsRequest : IRequest<ApiResponse<PagedResult<OnPageExportDto>>>
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public Guid? ReportId { get; set; }
    /// <summary>Only the exports of reports of this website (the web app passes the selected website).</summary>
    public Guid? WebsiteId { get; set; }
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? Format { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? To { get; set; }
    public string? SortBy { get; set; }
    public string? SortDirection { get; set; }
    /// <summary>The history view also lists archived exports.</summary>
    public bool IncludeArchived { get; set; }
}
