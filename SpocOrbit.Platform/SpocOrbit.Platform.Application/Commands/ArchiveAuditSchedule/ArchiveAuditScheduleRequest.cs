using MediatR;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.ArchiveAuditSchedule;

/// <summary>DG-ON-013 F2.1: archives a schedule (never executed again; its past executions stay in audit history). Archiving twice is allowed.</summary>
/// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
public class ArchiveAuditScheduleRequest : IRequest<ApiResponse<bool>>
{
    public Guid WebsiteId { get; set; }
    public Guid ScheduleId { get; set; }
}
