using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditHistory;

public class ListAuditHistoryHandler : IRequestHandler<ListAuditHistoryRequest, ApiResponse<PagedResult<AuditHistoryItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<AuditHistoryItemDto>>> Handle(ListAuditHistoryRequest request, CancellationToken cancellationToken)
    {
        var filter = new AuditHistoryFilter(request.Page, request.PageSize, request.Search, request.Status, request.Type,
            request.From, request.To, request.SortBy, request.SortDirection);
        var page = await _serviceContainer.AuditHistoryService
            .ListHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, filter, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<AuditHistoryItemDto>>.Ok(page);
    }
}
