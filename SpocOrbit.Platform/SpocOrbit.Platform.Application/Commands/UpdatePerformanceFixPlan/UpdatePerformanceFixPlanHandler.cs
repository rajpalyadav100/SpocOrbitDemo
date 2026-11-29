using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixPlan;

public class UpdatePerformanceFixPlanHandler : IRequestHandler<UpdatePerformanceFixPlanRequest, ApiResponse<FixPlanDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdatePerformanceFixPlanHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixPlanDto>> Handle(UpdatePerformanceFixPlanRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.UpdatePlanAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PlanId, new FixPlanUpdateInput(request.Title, request.Description, request.TargetScore, request.Status), cancellationToken).ConfigureAwait(false);
        return ApiResponse<FixPlanDto>.Ok(result);
    }
}
