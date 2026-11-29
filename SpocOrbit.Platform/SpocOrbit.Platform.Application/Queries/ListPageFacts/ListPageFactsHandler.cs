using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.PageFacts;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListPageFacts;

public class ListPageFactsHandler : IRequestHandler<ListPageFactsRequest, ApiResponse<PagedResult<PageFactListItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPageFactsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<PageFactListItemDto>>> Handle(ListPageFactsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PageFactsService
            .ListAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.Search, request.Status, request.Type, request.Issues, request.SortBy,
                (request.SortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase), request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<PageFactListItemDto>>.Ok(result);
    }
}
