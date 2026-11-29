using MediatR;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportTechnicalSeo;

public class ExportTechnicalSeoHandler : IRequestHandler<ExportTechnicalSeoRequest, TechnicalExportDto>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportTechnicalSeoHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public Task<TechnicalExportDto> Handle(ExportTechnicalSeoRequest request, CancellationToken cancellationToken)
    {
        // Same filter construction as ListTechnicalFindingsHandler; search/status/direction are reused by the analysis scopes.
        var descending = (request.SortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase);
        var findingFilter = new TechnicalFindingFilter(request.Search, request.Severity, request.Category, request.Status, request.RuleCode,
            request.SortBy, descending);
        return _serviceContainer.TechnicalSeoService.PrepareExportAsync(_currentUser.OrganizationId, request.WebsiteId, request.CrawlJobId,
            request.Scope, findingFilter, request.Search, request.Status, descending, cancellationToken);
    }
}
