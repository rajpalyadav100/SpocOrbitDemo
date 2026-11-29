using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListPerformancePageMetrics;

public class ListPerformancePageMetricsHandler : IRequestHandler<ListPerformancePageMetricsRequest, ApiResponse<PagedResult<PerformanceMetricDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPerformancePageMetricsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<PerformanceMetricDto>>> Handle(ListPerformancePageMetricsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.ListPageMetricsAsync(_currentUser.OrganizationId, request.WebsiteId, request.PageId, new PerformanceMetricFilter(request.AuditId, request.Device, request.MeasurementType, request.Metric, request.DateFrom, request.DateTo), request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<PerformanceMetricDto>>.Ok(result);
    }
}
