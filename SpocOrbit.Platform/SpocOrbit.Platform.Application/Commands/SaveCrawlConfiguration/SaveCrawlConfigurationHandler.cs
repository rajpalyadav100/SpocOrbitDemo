using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.SaveCrawlConfiguration;

public class SaveCrawlConfigurationHandler : IRequestHandler<SaveCrawlConfigurationRequest, ApiResponse<CrawlConfigurationDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public SaveCrawlConfigurationHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CrawlConfigurationDto>> Handle(SaveCrawlConfigurationRequest request, CancellationToken cancellationToken)
    {
        var input = new SaveCrawlConfigurationInput(
            request.Name, request.Limits, request.Sources, request.SeedUrls, request.AllowedDomains, request.Policy, request.PostCrawlAnalyses);

        var configuration = await _serviceContainer.CrawlConfigurationService
            .SaveAsync(_currentUser.OrganizationId, request.WebsiteId, request.ConfigurationId, _currentUser.UserId, input, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<CrawlConfigurationDto>.Ok(configuration, "Crawl configuration saved.");
    }
}
