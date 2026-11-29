using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPageEvidence;

public class GetPageEvidenceHandler : IRequestHandler<GetPageEvidenceRequest, ApiResponse<RecEvidenceDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPageEvidenceHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecEvidenceDto>> Handle(GetPageEvidenceRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.RecommendationService.GetPageEvidenceAsync(_currentUser.OrganizationId, request.WebsiteId, request.PageUrl, request.AuditId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<RecEvidenceDto>.Ok(result);
    }
}
