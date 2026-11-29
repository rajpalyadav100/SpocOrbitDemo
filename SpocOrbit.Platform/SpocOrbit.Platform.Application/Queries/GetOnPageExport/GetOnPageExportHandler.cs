using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageExport;

public class GetOnPageExportHandler : IRequestHandler<GetOnPageExportRequest, ApiResponse<OnPageExportDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageExportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageExportDto>> Handle(GetOnPageExportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportExportService
            .GetAsync(_currentUser.OrganizationId, request.ExportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageExportDto>.Ok(result);
    }
}
