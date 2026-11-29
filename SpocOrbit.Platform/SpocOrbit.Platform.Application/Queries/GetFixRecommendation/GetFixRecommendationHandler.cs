using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetFixRecommendation;

public class GetFixRecommendationHandler : IRequestHandler<GetFixRecommendationRequest, ApiResponse<FixRecommendationDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetFixRecommendationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixRecommendationDto>> Handle(GetFixRecommendationRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.FixService
            .GetOrGenerateAsync(_currentUser.OrganizationId, _currentUser.UserId, request.Source, request.FindingId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<FixRecommendationDto>.Ok(result);
    }
}
