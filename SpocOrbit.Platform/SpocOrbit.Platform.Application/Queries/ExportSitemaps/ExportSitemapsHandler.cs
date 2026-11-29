using MediatR;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportSitemaps;

public class ExportSitemapsHandler : IRequestHandler<ExportSitemapsRequest, SitemapExportDto>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportSitemapsHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public Task<SitemapExportDto> Handle(ExportSitemapsRequest request, CancellationToken cancellationToken)
    {
        // Same filter construction as ListSitemapIssuesHandler and ListSitemapUrlsHandler; only the filter of the requested scope is used.
        var descending = SitemapValidation.IsDescending(request.SortDirection);
        var issueFilter = new SitemapIssueFilter(request.Search, request.Severity, request.RuleCode, request.SortBy, descending);
        var urlFilter = new SitemapUrlFilter(request.Search, request.Status, request.Indexability, request.CanonicalStatus, request.FoundInCrawl, request.SortBy, descending);
        return _serviceContainer.SitemapAuditService.PrepareExportAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId, request.Scope,
            request.SitemapId, issueFilter, urlFilter, cancellationToken);
    }
}
