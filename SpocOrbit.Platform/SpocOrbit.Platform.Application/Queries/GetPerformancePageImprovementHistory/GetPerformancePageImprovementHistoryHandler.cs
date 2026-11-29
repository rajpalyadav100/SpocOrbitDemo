using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetPerformancePageImprovementHistory;

public class GetPerformancePageImprovementHistoryHandler : IRequestHandler<GetPerformancePageImprovementHistoryRequest, ApiResponse<IReadOnlyList<PerformanceTimelineEventDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetPerformancePageImprovementHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<PerformanceTimelineEventDto>>> Handle(GetPerformancePageImprovementHistoryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceComparisonService.GetImprovementHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.PageId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<PerformanceTimelineEventDto>>.Ok(result);
    }
}
