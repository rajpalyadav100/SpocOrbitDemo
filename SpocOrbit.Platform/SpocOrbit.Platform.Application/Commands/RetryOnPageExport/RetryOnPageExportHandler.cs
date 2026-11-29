using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RetryOnPageExport;

public class RetryOnPageExportHandler : IRequestHandler<RetryOnPageExportRequest, ApiResponse<OnPageExportDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RetryOnPageExportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageExportDto>> Handle(RetryOnPageExportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportExportService
            .RetryAsync(_currentUser.OrganizationId, _currentUser.UserId, request.ExportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageExportDto>.Ok(result);
    }
}
