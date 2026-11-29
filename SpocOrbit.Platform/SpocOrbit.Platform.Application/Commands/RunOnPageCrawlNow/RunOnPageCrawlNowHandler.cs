using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Commands.RunOnPageCrawlNow;

/// <summary>DG-ON-017: thin handler over <see cref="IOnPageSettingsService.RunNowAsync"/>.</summary>
public class RunOnPageCrawlNowHandler : IRequestHandler<RunOnPageCrawlNowRequest, ApiResponse<RunCrawlNowDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public RunOnPageCrawlNowHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<RunCrawlNowDto>> Handle(RunOnPageCrawlNowRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.OnPageSettingsService
            .RunNowAsync(_currentUser.OrganizationId, _currentUser.UserId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<RunCrawlNowDto>.Ok(result, result.AlreadyRunning ? "A crawl is already running for this website." : "Crawl queued.");
    }
}
