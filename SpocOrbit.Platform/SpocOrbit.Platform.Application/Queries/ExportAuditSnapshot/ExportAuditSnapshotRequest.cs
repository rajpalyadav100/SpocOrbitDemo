using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;

namespace SpocOrbit.Platform.Application.Queries.ExportAuditSnapshot;

/// <summary>Design gap 6: download of one audit snapshot (its stored issues as CSV). 404 for another tenant's or website's snapshot.</summary>
public class ExportAuditSnapshotRequest : IRequest<AuditHistoryExportDto>
{
    public Guid WebsiteId { get; set; }
    public Guid SnapshotId { get; set; }
}
