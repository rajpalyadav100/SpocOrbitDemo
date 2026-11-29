using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;
using MediatR;

namespace SpocOrbit.Platform.Application.Queries.GetCrawlStatus;

public class GetCrawlStatusHandler : IRequestHandler<GetCrawlStatusRequest, ApiResponse<CrawlStatusDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetCrawlStatusHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<CrawlStatusDto>> Handle(GetCrawlStatusRequest request, CancellationToken cancellationToken)
    {
        var status = await _serviceContainer.CrawlService
            .GetStatusAsync(_currentUser.OrganizationId, request.WebsiteId, cancellationToken).ConfigureAwait(false);
        return ApiResponse<CrawlStatusDto>.Ok(status);
    }
}
