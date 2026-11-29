using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListSitemapIssues;

public class ListSitemapIssuesHandler : IRequestHandler<ListSitemapIssuesRequest, ApiResponse<PagedResult<SitemapIssueDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListSitemapIssuesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<SitemapIssueDto>>> Handle(ListSitemapIssuesRequest request, CancellationToken cancellationToken)
    {
        var filter = new SitemapIssueFilter(request.Search, request.Severity, request.RuleCode, request.SortBy, SitemapValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.SitemapAuditService
            .ListIssuesAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<SitemapIssueDto>>.Ok(result);
    }
}
