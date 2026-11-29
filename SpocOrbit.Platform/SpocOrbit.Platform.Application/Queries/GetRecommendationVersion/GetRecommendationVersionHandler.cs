using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationVersion;

public class GetRecommendationVersionHandler : IRequestHandler<GetRecommendationVersionRequest, ApiResponse<RecVersionDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetRecommendationVersionHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecVersionDto>> Handle(GetRecommendationVersionRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.GetVersionAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, request.VersionId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<RecVersionDto>.Ok(result);
    }
}
