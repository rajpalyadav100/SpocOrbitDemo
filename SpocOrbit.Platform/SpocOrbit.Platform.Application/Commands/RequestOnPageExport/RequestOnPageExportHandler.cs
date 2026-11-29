using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RequestOnPageExport;

public class RequestOnPageExportHandler : IRequestHandler<RequestOnPageExportRequest, ApiResponse<OnPageExportDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RequestOnPageExportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageExportDto>> Handle(RequestOnPageExportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportExportService
            .RequestAsync(_currentUser.OrganizationId, _currentUser.UserId, new OnPageExportRequestInput(request.ReportId, request.Format, request.Dataset, request.Sections), request.IdempotencyKey, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageExportDto>.Ok(result);
    }
}
