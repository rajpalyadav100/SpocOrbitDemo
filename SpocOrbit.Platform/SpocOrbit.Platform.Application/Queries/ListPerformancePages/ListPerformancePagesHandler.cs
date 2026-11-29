using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListPerformancePages;

public class ListPerformancePagesHandler : IRequestHandler<ListPerformancePagesRequest, ApiResponse<PagedResult<PerformancePageListItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPerformancePagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<PerformancePageListItemDto>>> Handle(ListPerformancePagesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.ListPagesAsync(_currentUser.OrganizationId, request.WebsiteId, new PerformancePageFilter(request.AuditId, request.Search, request.Device, request.Source, request.MeasurementType, request.Rating, request.Metric, request.DateFrom, request.DateTo, request.SortBy, PerformanceValidation.IsDescending(request.SortDirection)), request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<PerformancePageListItemDto>>.Ok(result);
    }
}
