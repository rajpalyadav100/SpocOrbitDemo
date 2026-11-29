using MediatR;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportContentAnalysis;

public class ExportContentAnalysisHandler : IRequestHandler<ExportContentAnalysisRequest, ContentExportDto>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportContentAnalysisHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public Task<ContentExportDto> Handle(ExportContentAnalysisRequest request, CancellationToken cancellationToken)
    {
        var pageFilter = new ContentPageFilter(request.Search, request.Status, request.PageType, request.IssueState);
        var issueFilter = new ContentIssueFilter(request.Search, request.Severity, request.Status, request.Category, request.RuleCode);
        return _serviceContainer.ContentAnalysisService.PrepareExportAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId,
            request.Scope, pageFilter, issueFilter, cancellationToken);
    }
}
