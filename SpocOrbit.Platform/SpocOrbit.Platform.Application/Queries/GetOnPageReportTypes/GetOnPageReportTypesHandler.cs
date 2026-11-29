using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetOnPageReportTypes;

public class GetOnPageReportTypesHandler : IRequestHandler<GetOnPageReportTypesRequest, ApiResponse<IReadOnlyList<OnPageReportTypeDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetOnPageReportTypesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<OnPageReportTypeDto>>> Handle(GetOnPageReportTypesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .ListTypesAsync(_currentUser.OrganizationId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<OnPageReportTypeDto>>.Ok(result);
    }
}
