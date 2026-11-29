using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.DownloadOnPageExport;

/// <summary>DG-ON-014 F2.7: authorized download of a completed export file (every check runs server-side).</summary>
public class DownloadOnPageExportRequest : IRequest<ApiResponse<OnPageExportDownload>>
{
    public Guid ExportId { get; set; }
}
