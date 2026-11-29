using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdateCmsConnection;

public class UpdateCmsConnectionHandler : IRequestHandler<UpdateCmsConnectionRequest, ApiResponse<CmsConnectionDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdateCmsConnectionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsConnectionDto>> Handle(UpdateCmsConnectionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsConnectionService.UpdateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, new UpdateCmsConnectionInput(request.ConnectionId, request.Name, request.SiteIdentifier), cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsConnectionDto>.Ok(result, "CMS connection updated.");
    }
}
