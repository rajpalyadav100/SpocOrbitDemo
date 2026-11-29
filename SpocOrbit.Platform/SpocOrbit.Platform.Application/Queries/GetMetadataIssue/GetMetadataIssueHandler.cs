using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetMetadataIssue;

public class GetMetadataIssueHandler : IRequestHandler<GetMetadataIssueRequest, ApiResponse<MetadataIssueDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetMetadataIssueHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<MetadataIssueDetailDto>> Handle(GetMetadataIssueRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.MetadataAnalysisService
            .GetIssueAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.IssueId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<MetadataIssueDetailDto>.Ok(result);
    }
}
