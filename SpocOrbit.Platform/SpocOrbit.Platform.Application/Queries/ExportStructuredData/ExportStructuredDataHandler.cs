using MediatR;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportStructuredData;

/// <summary>GAP-07: builds the issue and entity filters the same way as the list handlers and prepares the CSV for the caller's organization.</summary>
public class ExportStructuredDataHandler : IRequestHandler<ExportStructuredDataRequest, StructuredDataExportDto>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportStructuredDataHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public Task<StructuredDataExportDto> Handle(ExportStructuredDataRequest request, CancellationToken cancellationToken)
    {
        var descending = StructuredDataValidation.IsDescending(request.SortDirection);
        var issueFilter = new StructuredDataIssueFilter(request.Search, request.RuleCode, request.SchemaType, request.Severity, request.Status, request.PageUrl, request.SortBy, descending);
        var entityFilter = new StructuredDataEntityFilter(request.Search, request.SchemaType, request.Format, request.ParsingStatus, request.ValidationStatus, request.SortBy, descending);
        return _serviceContainer.StructuredDataService.PrepareExportAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.Scope, issueFilter,
            entityFilter, cancellationToken);
    }
}
