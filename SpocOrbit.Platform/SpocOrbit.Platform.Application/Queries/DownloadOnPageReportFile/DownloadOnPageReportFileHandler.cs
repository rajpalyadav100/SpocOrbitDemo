using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.DownloadOnPageReportFile;

public class DownloadOnPageReportFileHandler : IRequestHandler<DownloadOnPageReportFileRequest, ApiResponse<OnPageExportDownload>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public DownloadOnPageReportFileHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageExportDownload>> Handle(DownloadOnPageReportFileRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportExportService
            .DownloadReportFileAsync(_currentUser.OrganizationId, request.ReportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageExportDownload>.Ok(result);
    }
}
