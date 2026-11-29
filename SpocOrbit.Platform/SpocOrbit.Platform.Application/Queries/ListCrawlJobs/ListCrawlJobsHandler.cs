using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.ListCrawlJobs;

public class ListCrawlJobsHandler : IRequestHandler<ListCrawlJobsRequest, ApiResponse<IReadOnlyList<CrawlJobDto>>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ListCrawlJobsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<IReadOnlyList<CrawlJobDto>>> Handle(ListCrawlJobsRequest request, CancellationToken cancellationToken)
    {
        var jobs = await _serviceContainer.CrawlService
            .ListJobsAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<IReadOnlyList<CrawlJobDto>>.Ok(jobs);
    }
}
