using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListSitemapUrls;

public class ListSitemapUrlsHandler : IRequestHandler<ListSitemapUrlsRequest, ApiResponse<PagedResult<SitemapUrlDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListSitemapUrlsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<SitemapUrlDto>>> Handle(ListSitemapUrlsRequest request, CancellationToken cancellationToken)
    {
        var filter = new SitemapUrlFilter(request.Search, request.Status, request.Indexability, request.CanonicalStatus, request.FoundInCrawl, request.SortBy,
            SitemapValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.SitemapAuditService
            .ListUrlsAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, request.SitemapId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<SitemapUrlDto>>.Ok(result);
    }
}
