using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportAuditHistory;

/// <summary>Design gap 6: prepares the audit history CSV; the tenant comes from the signed-in user only.</summary>
public class ExportAuditHistoryHandler : IRequestHandler<ExportAuditHistoryRequest, AuditHistoryExportDto>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportAuditHistoryHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public Task<AuditHistoryExportDto> Handle(ExportAuditHistoryRequest request, CancellationToken cancellationToken)
    {
        var filter = new AuditHistoryFilter(1, 1, request.Search, request.Status, request.Type, request.From, request.To, request.SortBy, request.SortDirection);
        return _serviceContainer.AuditHistoryService.ExportHistoryAsync(_currentUser.OrganizationId, request.WebsiteId, filter, cancellationToken);
    }
}
