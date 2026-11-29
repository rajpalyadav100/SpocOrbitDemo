using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCrawlConfiguration;

public class GetCrawlConfigurationHandler : IRequestHandler<GetCrawlConfigurationRequest, ApiResponse<CrawlConfigurationDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCrawlConfigurationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CrawlConfigurationDto>> Handle(GetCrawlConfigurationRequest request, CancellationToken cancellationToken)
    {
        var configuration = await _serviceContainer.CrawlConfigurationService
            .GetAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CrawlConfigurationDto>.Ok(configuration);
    }
}
