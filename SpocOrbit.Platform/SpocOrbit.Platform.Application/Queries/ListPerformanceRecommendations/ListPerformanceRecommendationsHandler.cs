using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListPerformanceRecommendations;

public class ListPerformanceRecommendationsHandler : IRequestHandler<ListPerformanceRecommendationsRequest, ApiResponse<PagedResult<PerformanceRecommendationDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPerformanceRecommendationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<PerformanceRecommendationDto>>> Handle(ListPerformanceRecommendationsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.ListRecommendationsAsync(_currentUser.OrganizationId, request.WebsiteId, new PerformanceRecommendationFilter(request.AuditId, request.PageId, request.Category, request.Priority, request.Status, request.Metric, request.Source, request.Search), request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<PerformanceRecommendationDto>>.Ok(result);
    }
}
