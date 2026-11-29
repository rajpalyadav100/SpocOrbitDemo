using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListWebsites;

public class ListWebsitesHandler : IRequestHandler<ListWebsitesRequest, ApiResponse<IReadOnlyList<WebsiteSummary>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListWebsitesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<WebsiteSummary>>> Handle(ListWebsitesRequest request, CancellationToken cancellationToken)
    {
        var websites = await _serviceContainer.WebsiteService
            .ListAsync(_currentUser.OrganizationId, request.IncludeArchived, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<WebsiteSummary>>.Ok(websites);
    }
}
