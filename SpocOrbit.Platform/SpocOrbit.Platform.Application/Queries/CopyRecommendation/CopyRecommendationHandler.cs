using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.CopyRecommendation;

public class CopyRecommendationHandler : IRequestHandler<CopyRecommendationRequest, ApiResponse<RecommendationCopyDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CopyRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecommendationCopyDto>> Handle(CopyRecommendationRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.CopyAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        return ApiResponse<RecommendationCopyDto>.Ok(result);
    }
}
