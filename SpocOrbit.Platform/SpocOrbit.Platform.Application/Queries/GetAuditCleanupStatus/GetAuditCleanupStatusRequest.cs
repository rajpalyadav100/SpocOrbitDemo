using MediatR;
using SpocOrbit.Platform.Application.Models.AuditRetention;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.GetAuditCleanupStatus;

/// <summary>DG-ON-013 F2.8: cleanup enabled flag, last run (result and failure detail), next run and how many records are currently eligible. Administrators only.</summary>
public class GetAuditCleanupStatusRequest : IRequest<ApiResponse<AuditCleanupStatusDto>>
{
    public Guid? WebsiteId { get; set; }
}
