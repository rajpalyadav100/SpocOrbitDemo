using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListFixGroups;

public class ListFixGroupsHandler : IRequestHandler<ListFixGroupsRequest, ApiResponse<PagedResult<FixGroupListItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListFixGroupsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<FixGroupListItemDto>>> Handle(ListFixGroupsRequest request, CancellationToken cancellationToken)
    {
        var filter = new FixGroupFilter(request.WebsiteId, request.Category, request.Confidence, request.FixType, request.Review, request.Q, request.Sort);
        var result = await _serviceContainer.FixCenterService
            .ListGroupsAsync(_currentUser.OrganizationId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<FixGroupListItemDto>>.Ok(result);
    }
}
