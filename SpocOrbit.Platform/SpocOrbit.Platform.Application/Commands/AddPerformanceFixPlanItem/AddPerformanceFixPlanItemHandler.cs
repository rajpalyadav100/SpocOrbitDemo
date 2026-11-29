using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.AddPerformanceFixPlanItem;

public class AddPerformanceFixPlanItemHandler : IRequestHandler<AddPerformanceFixPlanItemRequest, ApiResponse<FixPlanItemDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public AddPerformanceFixPlanItemHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixPlanItemDto>> Handle(AddPerformanceFixPlanItemRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.AddItemAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PlanId, new FixPlanItemInput(request.RecommendationId, request.Title, request.Description, request.MetricCode, request.Priority, request.Effort, request.Instructions, request.AssignedUserId, request.Notes), cancellationToken).ConfigureAwait(false);
        return ApiResponse<FixPlanItemDto>.Ok(result);
    }
}
