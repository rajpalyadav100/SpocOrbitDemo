using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendationActivity;

public class ListRecommendationActivityHandler : IRequestHandler<ListRecommendationActivityRequest, ApiResponse<IReadOnlyList<RecActivityDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListRecommendationActivityHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<RecActivityDto>>> Handle(ListRecommendationActivityRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.ListActivityAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<RecActivityDto>>.Ok(result);
    }
}
