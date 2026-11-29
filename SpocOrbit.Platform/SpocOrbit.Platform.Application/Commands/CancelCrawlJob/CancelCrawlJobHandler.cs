using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CancelCrawlJob;

public class CancelCrawlJobHandler : IRequestHandler<CancelCrawlJobRequest, ApiResponse<CrawlJobDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CancelCrawlJobHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CrawlJobDto>> Handle(CancelCrawlJobRequest request, CancellationToken cancellationToken)
    {
        var job = await _serviceContainer.CrawlService
            .CancelJobAsync(_currentUser.OrganizationId, request.JobId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CrawlJobDto>.Ok(job, "Crawl job cancelled.");
    }
}
