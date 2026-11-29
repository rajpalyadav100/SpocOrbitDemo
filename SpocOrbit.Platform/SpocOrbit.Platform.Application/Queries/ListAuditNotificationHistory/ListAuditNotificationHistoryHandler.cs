using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditNotificationHistory;

public class ListAuditNotificationHistoryHandler : IRequestHandler<ListAuditNotificationHistoryRequest, ApiResponse<PagedResult<AuditNotificationHistoryDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditNotificationHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<AuditNotificationHistoryDto>>> Handle(ListAuditNotificationHistoryRequest request, CancellationToken cancellationToken)
    {
        var page = await _serviceContainer.AuditNotificationService
            .ListHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.Status, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<AuditNotificationHistoryDto>>.Ok(page);
    }
}
