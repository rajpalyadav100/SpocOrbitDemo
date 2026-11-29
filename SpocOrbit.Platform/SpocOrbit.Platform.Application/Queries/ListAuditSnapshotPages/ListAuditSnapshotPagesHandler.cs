using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotPages;

public class ListAuditSnapshotPagesHandler : IRequestHandler<ListAuditSnapshotPagesRequest, ApiResponse<PagedResult<SnapshotPageDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditSnapshotPagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<SnapshotPageDto>>> Handle(ListAuditSnapshotPagesRequest request, CancellationToken cancellationToken)
    {
        var page = await _serviceContainer.AuditHistoryService
            .ListSnapshotPagesAsync(_currentUser.OrganizationId, request.WebsiteId, request.SnapshotId, request.Page, request.PageSize, request.Search, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<SnapshotPageDto>>.Ok(page);
    }
}
