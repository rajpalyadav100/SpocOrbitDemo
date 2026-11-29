using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CancelOnPageReport;

public class CancelOnPageReportHandler : IRequestHandler<CancelOnPageReportRequest, ApiResponse<OnPageReportDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CancelOnPageReportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportDto>> Handle(CancelOnPageReportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .CancelAsync(_currentUser.OrganizationId, request.ReportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportDto>.Ok(result);
    }
}
