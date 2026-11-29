using MediatR;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.GetAuditSnapshot;

/// <summary>DG-ON-013 F1.3: one audit snapshot as it was stored (never rebuilt from current findings).</summary>
public class GetAuditSnapshotRequest : IRequest<ApiResponse<AuditSnapshotDetailDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid SnapshotId { get; set; }
}
