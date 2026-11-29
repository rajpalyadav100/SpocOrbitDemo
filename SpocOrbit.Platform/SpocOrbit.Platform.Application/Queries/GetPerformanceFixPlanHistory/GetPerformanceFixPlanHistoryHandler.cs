using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlanHistory;

public class GetPerformanceFixPlanHistoryHandler : IRequestHandler<GetPerformanceFixPlanHistoryRequest, ApiResponse<PagedResult<FixPlanHistoryDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformanceFixPlanHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<FixPlanHistoryDto>>> Handle(GetPerformanceFixPlanHistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.GetHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.PlanId, request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<FixPlanHistoryDto>>.Ok(result);
    }
}
