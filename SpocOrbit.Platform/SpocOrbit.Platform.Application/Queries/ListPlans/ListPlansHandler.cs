using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Ports.In;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListPlans;

public class ListPlansHandler : IRequestHandler<ListPlansRequest, ApiResponse<IReadOnlyList<PlanSummary>>>
{
    private readonly IServiceContainer _serviceContainer;

    public ListPlansHandler(IServiceContainer serviceContainer) => _serviceContainer = serviceContainer;

    public async Task<ApiResponse<IReadOnlyList<PlanSummary>>> Handle(ListPlansRequest request, CancellationToken cancellationToken)
    {
        var plans = await _serviceContainer.PlanService.ListPlansAsync(cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<PlanSummary>>.Ok(plans);
    }
}
