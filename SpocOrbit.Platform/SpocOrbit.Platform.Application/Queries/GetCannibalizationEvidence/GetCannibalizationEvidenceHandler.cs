using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Keywords;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetCannibalizationEvidence;

public class GetCannibalizationEvidenceHandler : IRequestHandler<GetCannibalizationEvidenceRequest, ApiResponse<CannibalizationEvidenceDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCannibalizationEvidenceHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CannibalizationEvidenceDto>> Handle(GetCannibalizationEvidenceRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.CannibalizationService
            .GetEvidenceAsync(_currentUser.OrganizationId, request.WebsiteId, request.CandidateId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<CannibalizationEvidenceDto>.Ok(result);
    }
}
