using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListCrawlHistory;

public class ListCrawlHistoryHandler : IRequestHandler<ListCrawlHistoryRequest, ApiResponse<PagedResult<CrawlHistoryItemDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListCrawlHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<PagedResult<CrawlHistoryItemDto>>> Handle(ListCrawlHistoryRequest request, CancellationToken cancellationToken)
    {
        var page = await _serviceContainer.CrawlHistoryService
            .ListHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, request.Page, request.PageSize, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<PagedResult<CrawlHistoryItemDto>>.Ok(page);
    }
}
