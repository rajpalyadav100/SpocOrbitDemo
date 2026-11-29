using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetDashboardIssuesTrend;

/// <summary>BE-DASH-001: thin read-only handler.</summary>
public sealed class GetDashboardIssuesTrendHandler : IRequestHandler<GetDashboardIssuesTrendRequest, ApiResponse<IssuesTrendDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetDashboardIssuesTrendHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IssuesTrendDto>> Handle(GetDashboardIssuesTrendRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.DashboardService
            .GetIssuesTrendAsync(_currentUser.OrganizationId, request.ToQuery(), cancellationToken).ConfigureAwait(false);
        return ApiResponse<IssuesTrendDto>.Ok(result);
    }
}
