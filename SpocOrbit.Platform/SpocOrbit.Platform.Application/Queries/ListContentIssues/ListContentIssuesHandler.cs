using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListContentIssues;

public class ListContentIssuesHandler : IRequestHandler<ListContentIssuesRequest, ApiResponse<PagedResult<ContentIssueDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListContentIssuesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<ContentIssueDto>>> Handle(ListContentIssuesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ContentAnalysisService
            .ListIssuesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, new ContentIssueFilter(request.Search, request.Severity, request.Status, request.Category, request.RuleCode, request.SortBy, (request.SortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase)), request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<ContentIssueDto>>.Ok(result);
    }
}
