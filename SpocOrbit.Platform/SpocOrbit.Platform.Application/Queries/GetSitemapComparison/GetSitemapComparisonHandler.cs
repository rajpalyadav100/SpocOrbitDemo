using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapComparison;

public class GetSitemapComparisonHandler : IRequestHandler<GetSitemapComparisonRequest, ApiResponse<SitemapComparisonDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetSitemapComparisonHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SitemapComparisonDto>> Handle(GetSitemapComparisonRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SitemapAuditService
            .GetComparisonAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SitemapComparisonDto>.Ok(result);
    }
}
