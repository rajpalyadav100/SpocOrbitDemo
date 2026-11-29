using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceComparisons;

public class ListPerformanceComparisonsHandler : IRequestHandler<ListPerformanceComparisonsRequest, ApiResponse<IReadOnlyList<PerformanceComparisonDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPerformanceComparisonsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<PerformanceComparisonDto>>> Handle(ListPerformanceComparisonsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceComparisonService.ListComparisonsAsync(_currentUser.OrganizationId, request.WebsiteId, request.PageId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<PerformanceComparisonDto>>.Ok(result);
    }
}
