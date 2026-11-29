using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardSeoHealth;

/// <summary>BE-DASH-001: thin read-only handler.</summary>
public sealed class GetDashboardSeoHealthHandler : IRequestHandler<GetDashboardSeoHealthRequest, ApiResponse<SeoHealthDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetDashboardSeoHealthHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SeoHealthDto>> Handle(GetDashboardSeoHealthRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.DashboardService
            .GetSeoHealthAsync(_currentUser.OrganizationId, request.ToQuery(), cancellationToken).ConfigureAwait(false);
        return ApiResponse<SeoHealthDto>.Ok(result);
    }
}
