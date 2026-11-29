using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.ExplainPerformanceRecommendation;

public class ExplainPerformanceRecommendationHandler : IRequestHandler<ExplainPerformanceRecommendationRequest, ApiResponse<PerformanceExplainDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExplainPerformanceRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceExplainDto>> Handle(ExplainPerformanceRecommendationRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.ExplainRecommendationAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceExplainDto>.Ok(result);
    }
}
