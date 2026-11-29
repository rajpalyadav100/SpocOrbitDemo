using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReport;

public class GetOnPageReportHandler : IRequestHandler<GetOnPageReportRequest, ApiResponse<OnPageReportDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageReportHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportDto>> Handle(GetOnPageReportRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .GetAsync(_currentUser.OrganizationId, request.ReportId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportDto>.Ok(result);
    }
}
