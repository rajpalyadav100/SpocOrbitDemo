using MediatR;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.GetAuditSchedule;

/// <summary>DG-ON-013 F2.3: schedule configuration, status, next/last run, last execution outcome, estimated pages and the plan page limit.</summary>
public class GetAuditScheduleRequest : IRequest<ApiResponse<AuditScheduleDto>>
{
    public Guid WebsiteId { get; set; }
    public Guid ScheduleId { get; set; }
}
