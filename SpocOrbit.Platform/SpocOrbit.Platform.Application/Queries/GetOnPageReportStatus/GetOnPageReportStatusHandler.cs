using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportStatus;

public class GetOnPageReportStatusHandler : IRequestHandler<GetOnPageReportStatusRequest, ApiResponse<OnPageReportStatusDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageReportStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportStatusDto>> Handle(GetOnPageReportStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .GetStatusAsync(_currentUser.OrganizationId, request.ReportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportStatusDto>.Ok(result);
    }
}
