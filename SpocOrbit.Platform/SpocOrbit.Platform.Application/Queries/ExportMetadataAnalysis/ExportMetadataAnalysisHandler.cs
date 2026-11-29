using MediatR;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportMetadataAnalysis;

public class ExportMetadataAnalysisHandler : IRequestHandler<ExportMetadataAnalysisRequest, MetadataExportDto>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportMetadataAnalysisHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public Task<MetadataExportDto> Handle(ExportMetadataAnalysisRequest request, CancellationToken cancellationToken)
    {
        // Search is shared by both scopes; Status is read as Analyzed/Failed/... for pages and as Open/Resolved for issues.
        var pageFilter = new MetadataPageFilter(request.Search, request.Status, request.Indexability, request.IssueCategory, request.ContentType);
        var issueFilter = new MetadataIssueFilter(request.Search, request.Severity, request.Status, request.Category, request.IssueType, request.RuleCode);
        return _serviceContainer.MetadataAnalysisService.PrepareExportAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId,
            request.Scope, pageFilter, issueFilter, cancellationToken);
    }
}
