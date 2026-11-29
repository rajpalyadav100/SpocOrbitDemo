using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceRecommendation;

public class GetPerformanceRecommendationHandler : IRequestHandler<GetPerformanceRecommendationRequest, ApiResponse<PerformanceRecommendationDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformanceRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceRecommendationDto>> Handle(GetPerformanceRecommendationRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.GetRecommendationAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceRecommendationDto>.Ok(result);
    }
}
