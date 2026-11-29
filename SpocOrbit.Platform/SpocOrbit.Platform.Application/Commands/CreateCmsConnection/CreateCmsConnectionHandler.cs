using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CreateCmsConnection;

public class CreateCmsConnectionHandler : IRequestHandler<CreateCmsConnectionRequest, ApiResponse<CmsConnectionDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateCmsConnectionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsConnectionDto>> Handle(CreateCmsConnectionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsConnectionService.CreateAsync(_currentUser.OrganizationId, _currentUser.UserId, new CreateCmsConnectionInput(request.WebsiteId, request.Provider, request.Name, request.SiteIdentifier, request.CredentialRef), cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsConnectionDto>.Ok(result, "CMS connection created.");
    }
}
