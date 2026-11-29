using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetSitemap;

public class GetSitemapHandler : IRequestHandler<GetSitemapRequest, ApiResponse<SitemapDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetSitemapHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SitemapDetailDto>> Handle(GetSitemapRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SitemapAuditService
            .GetSitemapAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, request.SitemapId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SitemapDetailDto>.Ok(result);
    }
}
