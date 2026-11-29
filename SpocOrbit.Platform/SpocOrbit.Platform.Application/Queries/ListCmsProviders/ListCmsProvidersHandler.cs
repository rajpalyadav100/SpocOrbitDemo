using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListCmsProviders;

public class ListCmsProvidersHandler : IRequestHandler<ListCmsProvidersRequest, ApiResponse<IReadOnlyList<CmsProviderDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListCmsProvidersHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<CmsProviderDto>>> Handle(ListCmsProvidersRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsConnectionService.ListProvidersAsync(_currentUser.OrganizationId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<CmsProviderDto>>.Ok(result);
    }
}
