using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.CompareRecommendationVersions;

public class CompareRecommendationVersionsHandler : IRequestHandler<CompareRecommendationVersionsRequest, ApiResponse<RecVersionCompareDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CompareRecommendationVersionsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecVersionCompareDto>> Handle(CompareRecommendationVersionsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.CompareVersionsAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, request.FromVersionId, request.ToVersionId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<RecVersionCompareDto>.Ok(result);
    }
}
