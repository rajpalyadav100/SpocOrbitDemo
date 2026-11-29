using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CancelOnPageExport;

public class CancelOnPageExportHandler : IRequestHandler<CancelOnPageExportRequest, ApiResponse<OnPageExportDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CancelOnPageExportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageExportDto>> Handle(CancelOnPageExportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportExportService
            .CancelAsync(_currentUser.OrganizationId, request.ExportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageExportDto>.Ok(result);
    }
}
