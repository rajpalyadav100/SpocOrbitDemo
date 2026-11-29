using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixItemStatus;

public class UpdatePerformanceFixItemStatusHandler : IRequestHandler<UpdatePerformanceFixItemStatusRequest, ApiResponse<FixPlanItemDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdatePerformanceFixItemStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixPlanItemDto>> Handle(UpdatePerformanceFixItemStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.UpdateItemStatusAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PlanId, request.ItemId, new FixPlanStatusInput(request.Status, request.Notes), cancellationToken).ConfigureAwait(false);
        return ApiResponse<FixPlanItemDto>.Ok(result);
    }
}
