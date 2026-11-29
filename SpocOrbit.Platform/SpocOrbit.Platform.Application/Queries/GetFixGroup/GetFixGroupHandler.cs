using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetFixGroup;

public class GetFixGroupHandler : IRequestHandler<GetFixGroupRequest, ApiResponse<FixGroupDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetFixGroupHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixGroupDetailDto>> Handle(GetFixGroupRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.FixCenterService
            .GetGroupAsync(_currentUser.OrganizationId, request.RuleCode, request.WebsiteId, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<FixGroupDetailDto>.Ok(result);
    }
}
