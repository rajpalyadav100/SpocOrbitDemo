using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapSummary;

public class GetSitemapSummaryHandler : IRequestHandler<GetSitemapSummaryRequest, ApiResponse<SitemapSummaryDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetSitemapSummaryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SitemapSummaryDto>> Handle(GetSitemapSummaryRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SitemapAuditService
            .GetSummaryAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SitemapSummaryDto>.Ok(result);
    }
}
