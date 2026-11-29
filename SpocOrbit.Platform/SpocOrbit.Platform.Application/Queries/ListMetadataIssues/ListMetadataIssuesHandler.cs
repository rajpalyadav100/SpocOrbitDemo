using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListMetadataIssues;

public class ListMetadataIssuesHandler : IRequestHandler<ListMetadataIssuesRequest, ApiResponse<PagedResult<MetadataIssueDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListMetadataIssuesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<MetadataIssueDto>>> Handle(ListMetadataIssuesRequest request, CancellationToken cancellationToken)
    {
        var filter = new MetadataIssueFilter(request.Search, request.Severity, request.Status, request.Category, request.IssueType, request.RuleCode,
            request.SortBy, (request.SortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase));
        var result = await _serviceContainer.MetadataAnalysisService
            .ListIssuesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<MetadataIssueDto>>.Ok(result);
    }
}
