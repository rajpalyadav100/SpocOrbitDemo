using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ExplainRecommendation;

public class ExplainRecommendationHandler : IRequestHandler<ExplainRecommendationRequest, ApiResponse<AiExplainDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExplainRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AiExplainDto>> Handle(ExplainRecommendationRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationAiService.ExplainAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.Id, request.IdempotencyKey, cancellationToken).ConfigureAwait(false);
        return ApiResponse<AiExplainDto>.Ok(result);
    }
}
