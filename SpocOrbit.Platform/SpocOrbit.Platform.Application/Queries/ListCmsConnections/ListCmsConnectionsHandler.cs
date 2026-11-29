using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListCmsConnections;

public class ListCmsConnectionsHandler : IRequestHandler<ListCmsConnectionsRequest, ApiResponse<IReadOnlyList<CmsConnectionDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListCmsConnectionsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<CmsConnectionDto>>> Handle(ListCmsConnectionsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsConnectionService.ListAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<CmsConnectionDto>>.Ok(result);
    }
}
