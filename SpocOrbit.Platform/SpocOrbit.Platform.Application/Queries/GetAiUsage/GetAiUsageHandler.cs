using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetAiUsage;

public class GetAiUsageHandler : IRequestHandler<GetAiUsageRequest, ApiResponse<AiUsageDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetAiUsageHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<AiUsageDetailDto>> Handle(GetAiUsageRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationAiService.GetUsageAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<AiUsageDetailDto>.Ok(result);
    }
}
