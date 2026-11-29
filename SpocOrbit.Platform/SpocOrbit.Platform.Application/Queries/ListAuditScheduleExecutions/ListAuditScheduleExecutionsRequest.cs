using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditScheduleExecutions;

/// <summary>DG-ON-013 F2.3/F2.9: audits (crawl jobs) started by a schedule, newest first, with their status, failure reason and snapshot.</summary>
public class ListAuditScheduleExecutionsRequest : IRequest<ApiResponse<PagedResult<AuditScheduleExecutionDto>>>
{
    public Guid WebsiteId { get; set; }
    public Guid ScheduleId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
