using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSnapshotRecommendations;

public class ListAuditSnapshotRecommendationsHandler : IRequestHandler<ListAuditSnapshotRecommendationsRequest, ApiResponse<PagedResult<SnapshotRecommendationDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListAuditSnapshotRecommendationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<SnapshotRecommendationDto>>> Handle(ListAuditSnapshotRecommendationsRequest request, CancellationToken cancellationToken)
    {
        var page = await _serviceContainer.AuditHistoryService
            .ListSnapshotRecommendationsAsync(_currentUser.OrganizationId, request.WebsiteId, request.SnapshotId, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<SnapshotRecommendationDto>>.Ok(page);
    }
}
