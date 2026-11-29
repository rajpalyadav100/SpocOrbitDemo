using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.CompareAuditSnapshots;

/// <summary>DG-ON-013 F1.4: compares two snapshots of one website. The pair is stored once, so repeating the request returns the stored comparison.</summary>
public class CompareAuditSnapshotsRequest : IRequest<ApiResponse<AuditComparisonDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid FromSnapshotId { get; set; }
    public Guid ToSnapshotId { get; set; }
}
