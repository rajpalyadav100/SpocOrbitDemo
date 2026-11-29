using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Cms;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListCmsEligibleRecommendations;

public class ListCmsEligibleRecommendationsHandler : IRequestHandler<ListCmsEligibleRecommendationsRequest, ApiResponse<IReadOnlyList<CmsEligibleRecommendationDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListCmsEligibleRecommendationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<CmsEligibleRecommendationDto>>> Handle(ListCmsEligibleRecommendationsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CmsChangeService.ListEligibleRecommendationsAsync(_currentUser.OrganizationId, request.WebsiteId, request.ConnectionId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<CmsEligibleRecommendationDto>>.Ok(result);
    }
}
