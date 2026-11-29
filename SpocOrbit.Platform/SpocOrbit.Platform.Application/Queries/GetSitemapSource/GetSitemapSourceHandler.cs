using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapSource;

/// <summary>Design gap 7: returns the stored source of one sitemap file; the tenant comes from the signed-in user only.</summary>
public class GetSitemapSourceHandler : IRequestHandler<GetSitemapSourceRequest, ApiResponse<SitemapSourceDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetSitemapSourceHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SitemapSourceDto>> Handle(GetSitemapSourceRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SitemapAuditService
            .GetSitemapSourceAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, request.SitemapId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SitemapSourceDto>.Ok(result);
    }
}
