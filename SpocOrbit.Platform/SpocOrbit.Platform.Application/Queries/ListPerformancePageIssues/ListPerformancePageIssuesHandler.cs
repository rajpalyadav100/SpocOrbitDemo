using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListPerformancePageIssues;

public class ListPerformancePageIssuesHandler : IRequestHandler<ListPerformancePageIssuesRequest, ApiResponse<PagedResult<PerformanceIssueDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListPerformancePageIssuesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<PerformanceIssueDto>>> Handle(ListPerformancePageIssuesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.PerformanceService.ListPageIssuesAsync(_currentUser.OrganizationId, request.WebsiteId, request.PageId, request.AuditId, request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<PerformanceIssueDto>>.Ok(result);
    }
}
