using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Application.Queries.ExportAuditSnapshot;

/// <summary>Design gap 6: prepares the snapshot CSV; the tenant comes from the signed-in user only.</summary>
public class ExportAuditSnapshotHandler : IRequestHandler<ExportAuditSnapshotRequest, AuditHistoryExportDto>
{
    private readonly IServiceContainer _serviceContainer;
    private readonly ICurrentUser _currentUser;

    public ExportAuditSnapshotHandler(IServiceContainer serviceContainer, ICurrentUser currentUser)
    {
        _serviceContainer = serviceContainer;
        _currentUser = currentUser;
    }

    public Task<AuditHistoryExportDto> Handle(ExportAuditSnapshotRequest request, CancellationToken cancellationToken) =>
        _serviceContainer.AuditHistoryService.ExportSnapshotAsync(_currentUser.OrganizationId, request.WebsiteId, request.SnapshotId, cancellationToken);
}
