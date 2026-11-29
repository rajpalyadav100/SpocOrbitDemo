using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCrawlJob;

public class GetCrawlJobHandler : IRequestHandler<GetCrawlJobRequest, ApiResponse<CrawlJobDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCrawlJobHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CrawlJobDetailDto>> Handle(GetCrawlJobRequest request, CancellationToken cancellationToken)
    {
        var job = await _serviceContainer.CrawlHistoryService
            .GetJobAsync(_currentUser.OrganizationId, request.WebsiteId, request.JobId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CrawlJobDetailDto>.Ok(job);
    }
}
