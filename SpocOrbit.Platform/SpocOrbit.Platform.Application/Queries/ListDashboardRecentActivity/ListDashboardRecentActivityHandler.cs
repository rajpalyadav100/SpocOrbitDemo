using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListDashboardRecentActivity;

/// <summary>BE-DASH-001: thin read-only handler.</summary>
public sealed class ListDashboardRecentActivityHandler : IRequestHandler<ListDashboardRecentActivityRequest, ApiResponse<RecentActivityDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListDashboardRecentActivityHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RecentActivityDto>> Handle(ListDashboardRecentActivityRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.DashboardService
            .GetRecentActivityAsync(_currentUser.OrganizationId, request.ToQuery(), request.Limit, cancellationToken).ConfigureAwait(false);
        return ApiResponse<RecentActivityDto>.Ok(result);
    }
}
