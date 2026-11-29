using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditCleanupHistory;

public class ListAuditCleanupHistoryHandler : IRequestHandler<ListAuditCleanupHistoryRequest, ApiResponse<PagedResult<CleanupRunDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditCleanupHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<CleanupRunDto>>> Handle(ListAuditCleanupHistoryRequest request, CancellationToken cancellationToken)
    {
        var page = await _serviceContainer.AuditRetentionService
            .ListCleanupHistoryAsync(_currentUser.OrganizationId, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<CleanupRunDto>>.Ok(page);
    }
}
