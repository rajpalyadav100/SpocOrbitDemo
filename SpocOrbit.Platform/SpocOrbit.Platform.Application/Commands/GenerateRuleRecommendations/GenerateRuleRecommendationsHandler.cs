using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.GenerateRuleRecommendations;

public class GenerateRuleRecommendationsHandler : IRequestHandler<GenerateRuleRecommendationsRequest, ApiResponse<GenerateRuleRecommendationsResultDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GenerateRuleRecommendationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<GenerateRuleRecommendationsResultDto>> Handle(GenerateRuleRecommendationsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.GenerateRulesAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.AuditId, request.IdempotencyKey, cancellationToken).ConfigureAwait(false);
        return ApiResponse<GenerateRuleRecommendationsResultDto>.Ok(result, "Rule-based recommendations generated.");
    }
}
