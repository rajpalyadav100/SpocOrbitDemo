using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.DownloadOnPageExport;

public class DownloadOnPageExportHandler : IRequestHandler<DownloadOnPageExportRequest, ApiResponse<OnPageExportDownload>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public DownloadOnPageExportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageExportDownload>> Handle(DownloadOnPageExportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportExportService
            .DownloadAsync(_currentUser.OrganizationId, request.ExportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageExportDownload>.Ok(result);
    }
}
