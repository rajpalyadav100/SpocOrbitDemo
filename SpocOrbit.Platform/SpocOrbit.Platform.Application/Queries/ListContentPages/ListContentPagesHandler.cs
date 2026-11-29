using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListContentPages;

public class ListContentPagesHandler : IRequestHandler<ListContentPagesRequest, ApiResponse<PagedResult<ContentPageDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListContentPagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<ContentPageDto>>> Handle(ListContentPagesRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ContentAnalysisService
            .ListPagesAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, new ContentPageFilter(request.Search, request.Status, request.PageType, request.IssueState, request.SortBy, (request.SortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase)), request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<ContentPageDto>>.Ok(result);
    }
}
