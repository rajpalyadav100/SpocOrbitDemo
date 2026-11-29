using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Recommendations;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Seo.Recommendations;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListRecommendations;

public class ListRecommendationsHandler : IRequestHandler<ListRecommendationsRequest, ApiResponse<PagedResult<RecommendationListItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListRecommendationsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<RecommendationListItemDto>>> Handle(ListRecommendationsRequest request, CancellationToken cancellationToken)
    {
        var filter = new RecommendationFilter(request.WebsiteId, request.AuditId, request.Search, request.Type, request.Priority, request.Status, request.Source, null, null, null,
            request.DateFrom, request.DateTo, request.SortBy, string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase), request.Tag);
        var page = await _serviceContainer.RecommendationService.ListAsync(_currentUser.OrganizationId, filter, request.PageNumber, request.PageSize, cancellationToken).ConfigureAwait(false);
        var isAdmin = RecommendationContract.IsAdmin(_currentUser.Roles);
        var result = page with { Items = page.Items.Select(i => RecommendationContract.Enrich(i, isAdmin)).ToList() };
        return ApiResponse<PagedResult<RecommendationListItemDto>>.Ok(result);
    }
}
