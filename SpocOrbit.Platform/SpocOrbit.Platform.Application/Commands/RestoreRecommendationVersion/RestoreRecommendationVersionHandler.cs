using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.RestoreRecommendationVersion;

public class RestoreRecommendationVersionHandler : IRequestHandler<RestoreRecommendationVersionRequest, ApiResponse<RecommendationDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RestoreRecommendationVersionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecommendationDetailDto>> Handle(RestoreRecommendationVersionRequest request, CancellationToken cancellationToken)
    {
        var restored = await _serviceContainer.RecommendationService.RestoreVersionAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.Id, request.VersionId, request.IdempotencyKey, cancellationToken).ConfigureAwait(false);
        var result = RecommendationContract.Enrich(restored, RecommendationContract.IsAdmin(_currentUser.Roles));
        return ApiResponse<RecommendationDetailDto>.Ok(result, "Version restored as a new version.");
    }
}
