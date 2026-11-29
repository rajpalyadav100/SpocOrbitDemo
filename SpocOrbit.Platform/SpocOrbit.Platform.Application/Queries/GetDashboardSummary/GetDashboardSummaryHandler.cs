using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardSummary;

/// <summary>BE-DASH-001: thin read-only handler.</summary>
public sealed class GetDashboardSummaryHandler : IRequestHandler<GetDashboardSummaryRequest, ApiResponse<DashboardSummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetDashboardSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<DashboardSummaryDto>> Handle(GetDashboardSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.DashboardService
            .GetSummaryAsync(_currentUser.OrganizationId, request.ToQuery(), cancellationToken).ConfigureAwait(false);
        return ApiResponse<DashboardSummaryDto>.Ok(result);
    }
}
