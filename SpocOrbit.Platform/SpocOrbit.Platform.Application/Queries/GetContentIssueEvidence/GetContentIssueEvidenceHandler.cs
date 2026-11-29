using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetContentIssueEvidence;

public class GetContentIssueEvidenceHandler : IRequestHandler<GetContentIssueEvidenceRequest, ApiResponse<ContentEvidenceDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetContentIssueEvidenceHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ContentEvidenceDto>> Handle(GetContentIssueEvidenceRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ContentAnalysisService
            .GetIssueEvidenceAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.IssueId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ContentEvidenceDto>.Ok(result);
    }
}
