using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCrawlPostRuns;

/// <summary>GAP-08: reads the crawl job's post-crawl analyses for the caller's organization (read only).</summary>
public class GetCrawlPostRunsHandler : IRequestHandler<GetCrawlPostRunsRequest, ApiResponse<CrawlPostRunsDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCrawlPostRunsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CrawlPostRunsDto>> Handle(GetCrawlPostRunsRequest request, CancellationToken cancellationToken)
    {
        var runs = await _serviceContainer.CrawlHistoryService
            .GetPostRunsAsync(_currentUser.OrganizationId, request.WebsiteId, request.JobId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CrawlPostRunsDto>.Ok(runs);
    }
}
