using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendationVersions;

public class ListRecommendationVersionsHandler : IRequestHandler<ListRecommendationVersionsRequest, ApiResponse<IReadOnlyList<RecVersionDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListRecommendationVersionsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<RecVersionDto>>> Handle(ListRecommendationVersionsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.ListVersionsAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<RecVersionDto>>.Ok(result);
    }
}
