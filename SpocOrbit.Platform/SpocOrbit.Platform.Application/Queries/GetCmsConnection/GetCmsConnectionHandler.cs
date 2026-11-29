using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetCmsConnection;

public class GetCmsConnectionHandler : IRequestHandler<GetCmsConnectionRequest, ApiResponse<CmsConnectionDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCmsConnectionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CmsConnectionDto>> Handle(GetCmsConnectionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsConnectionService.GetAsync(_currentUser.OrganizationId, request.WebsiteId, request.ConnectionId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CmsConnectionDto>.Ok(result);
    }
}
