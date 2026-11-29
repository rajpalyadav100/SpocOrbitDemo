using MediatR;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.GetAuditRetentionPolicy;

/// <summary>DG-ON-013 F2.8: the effective audit retention policy (website override, else organization policy, else plan default) with its limits.</summary>
public class GetAuditRetentionPolicyRequest : IRequest<ApiResponse<AuditRetentionPolicyDto>>
{
    public Guid? WebsiteId { get; set; }
}
