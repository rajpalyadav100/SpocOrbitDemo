using MediatR;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.UpdateAuditRetentionPolicy;

/// <summary>DG-ON-013 F2.6: sets the organization-wide retention policy, or a website override when <see cref="WebsiteId"/> is given. Needs an administrator; every change is logged.</summary>
public class UpdateAuditRetentionPolicyRequest : IRequest<ApiResponse<AuditRetentionPolicyDto>>
{
    public Guid? WebsiteId { get; set; }
    public int SnapshotRetentionDays { get; set; }
    public int PageDataRetentionDays { get; set; }
    public int ComparisonRetentionDays { get; set; }
    public bool AutoCleanupEnabled { get; set; }
}
