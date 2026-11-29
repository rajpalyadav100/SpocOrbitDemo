using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ListSitemaps;

public class ListSitemapsHandler : IRequestHandler<ListSitemapsRequest, ApiResponse<PagedResult<SitemapDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListSitemapsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<SitemapDto>>> Handle(ListSitemapsRequest request, CancellationToken cancellationToken)
    {
        var filter = new SitemapListFilter(request.Search, request.Type, request.Status, request.Discovery, request.SortBy, SitemapValidation.IsDescending(request.SortDirection));
        var result = await _serviceContainer.SitemapAuditService
            .ListSitemapsAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, filter, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<SitemapDto>>.Ok(result);
    }
}
