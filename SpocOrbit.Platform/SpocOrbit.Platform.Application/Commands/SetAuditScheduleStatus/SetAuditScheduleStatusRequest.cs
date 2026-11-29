using MediatR;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.SetAuditScheduleStatus;

/// <summary>DG-ON-013 F2.1: enables (Active) or disables a schedule. A disabled schedule is never executed. Re-enabling recomputes the next run and resets the failure count.</summary>
/// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
public class SetAuditScheduleStatusRequest : IRequest<ApiResponse<AuditScheduleDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ScheduleId { get; set; }
    public string Status { get; set; } = "";
}
