using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendation;

public class GetRecommendationHandler : IRequestHandler<GetRecommendationRequest, ApiResponse<RecommendationDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecommendationDetailDto>> Handle(GetRecommendationRequest request, CancellationToken cancellationToken)
    {
        var detail = await _serviceContainer.RecommendationService.GetAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        var result = RecommendationContract.Enrich(detail, RecommendationContract.IsAdmin(_currentUser.Roles));
        return ApiResponse<RecommendationDetailDto>.Ok(result);
    }
}
