using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetStructuredDataIssue;

public class GetStructuredDataIssueHandler : IRequestHandler<GetStructuredDataIssueRequest, ApiResponse<StructuredDataIssueDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetStructuredDataIssueHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<StructuredDataIssueDetailDto>> Handle(GetStructuredDataIssueRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.StructuredDataService
            .GetIssueAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.IssueId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<StructuredDataIssueDetailDto>.Ok(result);
    }
}
