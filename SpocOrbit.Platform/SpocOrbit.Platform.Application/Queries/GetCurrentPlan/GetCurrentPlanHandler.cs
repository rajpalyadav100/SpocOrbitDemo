using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Exceptions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCurrentPlan;

public class GetCurrentPlanHandler : IRequestHandler<GetCurrentPlanRequest, ApiResponse<CurrentPlanResponse>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCurrentPlanHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CurrentPlanResponse>> Handle(GetCurrentPlanRequest request, CancellationToken cancellationToken)
    {
        if (!_currentUser.HasOrganization)
        {
            throw new ForbiddenException("Select a workspace to view its plan.");
        }

        var current = await _serviceContainer.PlanService
            .GetCurrentPlanAsync(_currentUser.OrganizationId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CurrentPlanResponse>.Ok(current);
    }
}
