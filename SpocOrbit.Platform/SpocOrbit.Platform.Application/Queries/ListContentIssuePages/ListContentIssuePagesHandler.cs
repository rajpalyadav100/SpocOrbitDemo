using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListContentIssuePages;

public class ListContentIssuePagesHandler : IRequestHandler<ListContentIssuePagesRequest, ApiResponse<PagedResult<ContentAffectedPageDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListContentIssuePagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<ContentAffectedPageDto>>> Handle(ListContentIssuePagesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ContentAnalysisService
            .ListIssuePagesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.IssueId, request.Search, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<ContentAffectedPageDto>>.Ok(result);
    }
}
