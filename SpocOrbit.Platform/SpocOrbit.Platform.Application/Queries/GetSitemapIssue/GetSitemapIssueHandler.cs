using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.GetSitemapIssue;

public class GetSitemapIssueHandler : IRequestHandler<GetSitemapIssueRequest, ApiResponse<SitemapIssueDetailDto>>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public GetSitemapIssueHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public async Task<ApiResponse<SitemapIssueDetailDto>> Handle(GetSitemapIssueRequest request, CancellationToken cancellationToken)
    {
        var result = await _serviceContainer.SitemapAuditService
            .GetIssueAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, request.IssueId, cancellationToken)
            .ConfigureAwait(false);
        return ApiResponse<SitemapIssueDetailDto>.Ok(result);
    }
}
