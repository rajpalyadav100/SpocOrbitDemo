using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixPlanItem;

public class UpdatePerformanceFixPlanItemHandler : IRequestHandler<UpdatePerformanceFixPlanItemRequest, ApiResponse<FixPlanItemDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public UpdatePerformanceFixPlanItemHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixPlanItemDto>> Handle(UpdatePerformanceFixPlanItemRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.UpdateItemAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PlanId, request.ItemId, new FixPlanItemUpdateInput(request.Title, request.Description, request.Priority, request.Effort, request.Instructions, request.AssignedUserId, request.Notes), cancellationToken).ConfigureAwait(false);
        return ApiResponse<FixPlanItemDto>.Ok(result);
    }
}
