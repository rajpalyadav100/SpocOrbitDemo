using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListLinksImagesIssues;

public class ListLinksImagesIssuesHandler : IRequestHandler<ListLinksImagesIssuesRequest, ApiResponse<PagedResult<LinksImagesIssueDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListLinksImagesIssuesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<LinksImagesIssueDto>>> Handle(ListLinksImagesIssuesRequest request, CancellationToken cancellationToken)
    {
        var filter = new LinksImagesIssueFilter(request.Search, request.Type, request.Status, request.Severity, request.Category, request.RuleCode, request.SortBy,
            LinksImagesValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.LinksImagesService
            .ListIssuesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<LinksImagesIssueDto>>.Ok(result);
    }
}
