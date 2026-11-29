using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListContentIssueHistory;

public class ListContentIssueHistoryHandler : IRequestHandler<ListContentIssueHistoryRequest, ApiResponse<IReadOnlyList<ContentIssueHistoryDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListContentIssueHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<ContentIssueHistoryDto>>> Handle(ListContentIssueHistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ContentAnalysisService
            .ListIssueHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.IssueId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<ContentIssueHistoryDto>>.Ok(result);
    }
}
