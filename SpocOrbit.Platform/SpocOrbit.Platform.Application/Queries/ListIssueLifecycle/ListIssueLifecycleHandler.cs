using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListIssueLifecycle;

public class ListIssueLifecycleHandler : IRequestHandler<ListIssueLifecycleRequest, ApiResponse<PagedResult<IssueLifecycleItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListIssueLifecycleHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<IssueLifecycleItemDto>>> Handle(ListIssueLifecycleRequest request, CancellationToken cancellationToken)
    {
        var filter = new LifecycleFilter(request.Page, request.PageSize, request.Classification, request.ReviewStatus, request.Search,
            request.Severity, request.Category, request.From, request.To, request.SortBy, request.SortDirection);
        var page = await _serviceContainer.AuditHistoryService
            .ListLifecycleAsync(_currentUser.OrganizationId, request.WebsiteId, filter, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<IssueLifecycleItemDto>>.Ok(page);
    }
}
