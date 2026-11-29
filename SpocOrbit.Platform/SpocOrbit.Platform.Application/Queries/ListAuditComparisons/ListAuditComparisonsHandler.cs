using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditComparisons;

public class ListAuditComparisonsHandler : IRequestHandler<ListAuditComparisonsRequest, ApiResponse<PagedResult<AuditComparisonListItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditComparisonsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<AuditComparisonListItemDto>>> Handle(ListAuditComparisonsRequest request, CancellationToken cancellationToken)
    {
        var page = await _serviceContainer.AuditHistoryService
            .ListComparisonsAsync(_currentUser.OrganizationId, request.WebsiteId, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<AuditComparisonListItemDto>>.Ok(page);
    }
}
