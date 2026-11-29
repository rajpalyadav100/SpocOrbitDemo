using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetContentIssue;

public class GetContentIssueHandler : IRequestHandler<GetContentIssueRequest, ApiResponse<ContentIssueDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetContentIssueHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<ContentIssueDetailDto>> Handle(GetContentIssueRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ContentAnalysisService
            .GetIssueAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.IssueId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<ContentIssueDetailDto>.Ok(result);
    }
}
