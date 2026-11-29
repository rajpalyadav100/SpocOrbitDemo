using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListDashboardWebsites;

/// <summary>BE-DASH-001: thin read-only handler.</summary>
public sealed class ListDashboardWebsitesHandler : IRequestHandler<ListDashboardWebsitesRequest, ApiResponse<DashboardWebsitesDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListDashboardWebsitesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<DashboardWebsitesDto>> Handle(ListDashboardWebsitesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.DashboardService
            .GetWebsitesAsync(_currentUser.OrganizationId, request.ToQuery(), request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<DashboardWebsitesDto>.Ok(result);
    }
}
