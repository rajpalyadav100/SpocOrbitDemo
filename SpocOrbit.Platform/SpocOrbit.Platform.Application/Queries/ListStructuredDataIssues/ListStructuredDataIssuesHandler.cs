using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListStructuredDataIssues;

public class ListStructuredDataIssuesHandler : IRequestHandler<ListStructuredDataIssuesRequest, ApiResponse<PagedResult<StructuredDataIssueDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListStructuredDataIssuesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<StructuredDataIssueDto>>> Handle(ListStructuredDataIssuesRequest request, CancellationToken cancellationToken)
    {
        var filter = new StructuredDataIssueFilter(request.Search, request.RuleCode, request.SchemaType, request.Severity, request.Status, request.PageUrl, request.SortBy,
            StructuredDataValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.StructuredDataService
            .ListIssuesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, filter, request.Page, request.PageSize, cancellationToken).ConfigureAwait(false);
        return ApiResponse<PagedResult<StructuredDataIssueDto>>.Ok(result);
    }
}
