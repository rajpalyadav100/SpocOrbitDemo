using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListContentSimilarity;

public class ListContentSimilarityHandler : IRequestHandler<ListContentSimilarityRequest, ApiResponse<PagedResult<ContentSimilarityDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListContentSimilarityHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<ContentSimilarityDto>>> Handle(ListContentSimilarityRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.ContentAnalysisService
            .ListSimilarityAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, new ContentSimilarityFilter(request.Search, request.MinScore, request.Kind), request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<ContentSimilarityDto>>.Ok(result);
    }
}
