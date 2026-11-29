using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListCmsChanges;

public class ListCmsChangesHandler : IRequestHandler<ListCmsChangesRequest, ApiResponse<PagedResult<CmsChangeDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListCmsChangesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<CmsChangeDto>>> Handle(ListCmsChangesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.ListAsync(_currentUser.OrganizationId, new CmsChangeFilter(request.WebsiteId, request.Status, request.PageNumber, request.PageSize), cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<CmsChangeDto>>.Ok(result);
    }
}
