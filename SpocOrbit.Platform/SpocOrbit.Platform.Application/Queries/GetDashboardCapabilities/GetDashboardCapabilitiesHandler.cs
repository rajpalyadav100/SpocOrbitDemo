using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardCapabilities;

/// <summary>BE-DASH-001: thin read-only handler.</summary>
public sealed class GetDashboardCapabilitiesHandler : IRequestHandler<GetDashboardCapabilitiesRequest, ApiResponse<DashboardCapabilitiesDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetDashboardCapabilitiesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<DashboardCapabilitiesDto>> Handle(GetDashboardCapabilitiesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.DashboardService
            .GetCapabilitiesAsync(_currentUser.OrganizationId, _currentUser.Roles, request.ToQuery(), cancellationToken).ConfigureAwait(false);
        return ApiResponse<DashboardCapabilitiesDto>.Ok(result);
    }
}
