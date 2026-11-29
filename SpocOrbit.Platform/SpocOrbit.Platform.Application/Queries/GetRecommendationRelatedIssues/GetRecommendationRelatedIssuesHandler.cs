using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationRelatedIssues;

public class GetRecommendationRelatedIssuesHandler : IRequestHandler<GetRecommendationRelatedIssuesRequest, ApiResponse<IReadOnlyList<RecFindingDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetRecommendationRelatedIssuesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<RecFindingDto>>> Handle(GetRecommendationRelatedIssuesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.GetRelatedIssuesAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<RecFindingDto>>.Ok(result);
    }
}
