using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotIssues;

public class ListAuditSnapshotIssuesHandler : IRequestHandler<ListAuditSnapshotIssuesRequest, ApiResponse<PagedResult<SnapshotIssueDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditSnapshotIssuesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<SnapshotIssueDto>>> Handle(ListAuditSnapshotIssuesRequest request, CancellationToken cancellationToken)
    {
        var filter = new SnapshotIssueFilter(request.Page, request.PageSize, request.Severity, request.Category, request.Search);
        var page = await _serviceContainer.AuditHistoryService
            .ListSnapshotIssuesAsync(_currentUser.OrganizationId, request.WebsiteId, request.SnapshotId, filter, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<SnapshotIssueDto>>.Ok(page);
    }
}
