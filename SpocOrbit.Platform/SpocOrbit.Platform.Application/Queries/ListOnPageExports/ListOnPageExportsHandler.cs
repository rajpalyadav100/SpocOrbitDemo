using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.OnPageReports;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Application.Core;

namespace SpocOrbit.Platform.Application.Queries.ListOnPageExports;

public class ListOnPageExportsHandler : IRequestHandler<ListOnPageExportsRequest, ApiResponse<PagedResult<OnPageExportDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListOnPageExportsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<OnPageExportDto>>> Handle(ListOnPageExportsRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageReportExportService
            .ListAsync(_currentUser.OrganizationId, new OnPageExportListFilter(request.Page, request.PageSize, request.ReportId, request.Search, request.Status,
                request.Format, request.From, request.To, request.SortBy, request.SortDirection, request.IncludeArchived, request.WebsiteId), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<OnPageExportDto>>.Ok(result);
    }
}
