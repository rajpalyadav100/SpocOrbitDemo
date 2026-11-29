using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Commands.CreatePerformanceFixPlan;

public class CreatePerformanceFixPlanHandler : IRequestHandler<CreatePerformanceFixPlanRequest, ApiResponse<FixPlanDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreatePerformanceFixPlanHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<FixPlanDto>> Handle(CreatePerformanceFixPlanRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.CreatePlanAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, request.PageId, new FixPlanCreateInput(request.Title, request.Description, request.TargetScore, request.BaselineAuditId, request.RecommendationIds), cancellationToken).ConfigureAwait(false);
        return ApiResponse<FixPlanDto>.Ok(result);
    }
}
