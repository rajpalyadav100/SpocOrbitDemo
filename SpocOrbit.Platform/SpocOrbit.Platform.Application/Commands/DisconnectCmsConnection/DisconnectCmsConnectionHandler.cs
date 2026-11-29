using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.DisconnectCmsConnection;

public class DisconnectCmsConnectionHandler : IRequestHandler<DisconnectCmsConnectionRequest, ApiResponse<object?>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public DisconnectCmsConnectionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<object?>> Handle(DisconnectCmsConnectionRequest request, CancellationToken cancellationToken)
    {
        await _serviceContainer.CmsConnectionService.DisconnectAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.ConnectionId, cancellationToken).ConfigureAwait(false);
        object? result = null;
        return ApiResponse<object?>.Ok(result, "CMS connection disconnected.");
    }
}
