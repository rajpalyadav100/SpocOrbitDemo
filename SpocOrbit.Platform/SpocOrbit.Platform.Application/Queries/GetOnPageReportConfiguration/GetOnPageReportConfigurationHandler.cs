using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportConfiguration;

public class GetOnPageReportConfigurationHandler : IRequestHandler<GetOnPageReportConfigurationRequest, ApiResponse<OnPageReportConfigurationDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageReportConfigurationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<OnPageReportConfigurationDto>> Handle(GetOnPageReportConfigurationRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .GetConfigurationAsync(_currentUser.OrganizationId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<OnPageReportConfigurationDto>.Ok(result);
    }
}
