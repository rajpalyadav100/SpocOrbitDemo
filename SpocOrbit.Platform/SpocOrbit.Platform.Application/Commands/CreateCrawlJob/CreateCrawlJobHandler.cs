using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.CreateCrawlJob;

public class CreateCrawlJobHandler : IRequestHandler<CreateCrawlJobRequest, ApiResponse<CrawlJobDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public CreateCrawlJobHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CrawlJobDto>> Handle(CreateCrawlJobRequest request, CancellationToken cancellationToken)
    {
        var job = await _serviceContainer.CrawlService
            .CreateJobAsync(_currentUser.OrganizationId, request.WebsiteId, new CreateCrawlJobInput(request.IdempotencyKey, null, request.ConfigurationId, request.Sources, request.SeedUrls), cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<CrawlJobDto>.Ok(job, "Crawl job queued.");
    }
}
