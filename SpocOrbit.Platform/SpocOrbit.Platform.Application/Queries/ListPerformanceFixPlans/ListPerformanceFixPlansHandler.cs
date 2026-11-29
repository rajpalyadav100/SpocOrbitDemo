using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceFixPlans;

public class ListPerformanceFixPlansHandler : IRequestHandler<ListPerformanceFixPlansRequest, ApiResponse<PagedResult<FixPlanListItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPerformanceFixPlansHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<FixPlanListItemDto>>> Handle(ListPerformanceFixPlansRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceFixPlanService.ListPlansAsync(_currentUser.OrganizationId, request.WebsiteId, request.PageId, request.Status, request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<FixPlanListItemDto>>.Ok(result);
    }
}
