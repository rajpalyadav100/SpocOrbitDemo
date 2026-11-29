using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Application.Core;

namespace SpocOrbit.Platform.Application.Queries.ListOnPageReports;

public class ListOnPageReportsHandler : IRequestHandler<ListOnPageReportsRequest, ApiResponse<PagedResult<OnPageReportDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListOnPageReportsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<OnPageReportDto>>> Handle(ListOnPageReportsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportService
            .ListAsync(_currentUser.OrganizationId, new OnPageReportListFilter(request.Page, request.PageSize, request.WebsiteId, request.Search,
                request.Status, request.ReportType, request.From, request.To, request.SortBy, request.SortDirection), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<OnPageReportDto>>.Ok(result);
    }
}
