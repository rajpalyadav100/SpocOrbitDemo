using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetFixCenterSummary;

public class GetFixCenterSummaryHandler : IRequestHandler<GetFixCenterSummaryRequest, ApiResponse<FixCenterSummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetFixCenterSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixCenterSummaryDto>> Handle(GetFixCenterSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.FixCenterService
            .GetSummaryAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<FixCenterSummaryDto>.Ok(result);
    }
}
