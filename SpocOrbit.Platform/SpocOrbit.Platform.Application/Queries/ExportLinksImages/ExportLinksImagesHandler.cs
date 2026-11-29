using MediatR;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportLinksImages;

public class ExportLinksImagesHandler : IRequestHandler<ExportLinksImagesRequest, LinksImagesExportDto>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportLinksImagesHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public Task<LinksImagesExportDto> Handle(ExportLinksImagesRequest request, CancellationToken cancellationToken)
    {
        var issueFilter = new LinksImagesIssueFilter(request.Search, request.Type, request.Status, request.Severity, request.Category, request.RuleCode);
        var linkFilter = new LinksImagesLinkFilter(request.Search, request.LinkType, request.Status, request.Redirecting);
        var imageFilter = new LinksImagesImageFilter(request.Search, request.AltStatus, request.Format, request.MinBytes, request.MaxBytes, request.ValidationStatus,
            request.Issue);
        return _serviceContainer.LinksImagesService.PrepareExportAsync(_currentUser.OrganizationId, request.WebsiteId, request.AuditId, request.Scope, issueFilter,
            linkFilter, imageFilter, cancellationToken);
    }
}
