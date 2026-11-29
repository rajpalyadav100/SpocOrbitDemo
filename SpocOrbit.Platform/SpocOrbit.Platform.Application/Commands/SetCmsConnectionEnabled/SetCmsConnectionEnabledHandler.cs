using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.SetCmsConnectionEnabled;

public class SetCmsConnectionEnabledHandler : IRequestHandler<SetCmsConnectionEnabledRequest, ApiResponse<CmsConnectionDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public SetCmsConnectionEnabledHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsConnectionDto>> Handle(SetCmsConnectionEnabledRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsConnectionService.SetEnabledAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.ConnectionId, request.Enabled, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsConnectionDto>.Ok(result, "CMS connection updated.");
    }
}
