using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListPageFactElements;

public class ListPageFactElementsHandler : IRequestHandler<ListPageFactElementsRequest, ApiResponse<PagedResult<PageFactElementDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPageFactElementsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<PageFactElementDto>>> Handle(ListPageFactElementsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PageFactsService
            .ListElementsAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.Type, request.Search, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<PageFactElementDto>>.Ok(result);
    }
}
