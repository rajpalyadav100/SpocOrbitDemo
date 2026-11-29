using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceOverview;

public class GetPerformanceOverviewHandler : IRequestHandler<GetPerformanceOverviewRequest, ApiResponse<PerformanceOverviewDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformanceOverviewHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PerformanceOverviewDto>> Handle(GetPerformanceOverviewRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.GetOverviewAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PerformanceOverviewDto>.Ok(result);
    }
}
