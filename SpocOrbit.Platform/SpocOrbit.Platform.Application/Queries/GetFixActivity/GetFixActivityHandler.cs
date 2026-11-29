using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetFixActivity;

public class GetFixActivityHandler : IRequestHandler<GetFixActivityRequest, ApiResponse<PagedResult<FixActivityDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetFixActivityHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<FixActivityDto>>> Handle(GetFixActivityRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.FixCenterService
            .GetActivityAsync(_currentUser.OrganizationId, request.Source, request.FindingId, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<FixActivityDto>>.Ok(result);
    }
}
