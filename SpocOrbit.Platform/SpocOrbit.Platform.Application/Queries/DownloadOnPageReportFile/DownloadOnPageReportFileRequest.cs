using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;

namespace SpocOrbit.Platform.Application.Queries.DownloadOnPageReportFile;

/// <summary>DG-ON-014 F2.7: authorized download of the file generated with a Flow 1 report.</summary>
public class DownloadOnPageReportFileRequest : IRequest<ApiResponse<OnPageExportDownload>>
{
    public Guid ReportId { get; set; }
}
