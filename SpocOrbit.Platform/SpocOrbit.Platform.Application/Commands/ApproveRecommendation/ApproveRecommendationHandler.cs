using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Commands.ApproveRecommendation;

public class ApproveRecommendationHandler : IRequestHandler<ApproveRecommendationRequest, ApiResponse<RecommendationDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ApproveRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecommendationDetailDto>> Handle(ApproveRecommendationRequest request, CancellationToken cancellationToken)
    {
        var changed = await _serviceContainer.RecommendationService.TransitionAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.Id, RecommendationStatus.Approved, request.CreateFixTask, cancellationToken).ConfigureAwait(false);
        var result = RecommendationContract.Enrich(changed, RecommendationContract.IsAdmin(_currentUser.Roles));
        return ApiResponse<RecommendationDetailDto>.Ok(result, "Recommendation approved.");
    }
}
