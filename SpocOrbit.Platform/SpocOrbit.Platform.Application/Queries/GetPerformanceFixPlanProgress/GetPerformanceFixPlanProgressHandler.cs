using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlanProgress;

public class GetPerformanceFixPlanProgressHandler : IRequestHandler<GetPerformanceFixPlanProgressRequest, ApiResponse<FixPlanProgressDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformanceFixPlanProgressHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixPlanProgressDto>> Handle(GetPerformanceFixPlanProgressRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.GetProgressAsync(_currentUser.OrganizationId, request.WebsiteId, request.PlanId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<FixPlanProgressDto>.Ok(result);
    }
}
