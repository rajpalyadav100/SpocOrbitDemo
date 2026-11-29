using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetRecommendationEvidence;

public class GetRecommendationEvidenceHandler : IRequestHandler<GetRecommendationEvidenceRequest, ApiResponse<RecEvidenceDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetRecommendationEvidenceHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecEvidenceDto>> Handle(GetRecommendationEvidenceRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.GetEvidenceAsync(_currentUser.OrganizationId, request.WebsiteId, request.Id, cancellationToken).ConfigureAwait(false);
        return ApiResponse<RecEvidenceDto>.Ok(result);
    }
}
