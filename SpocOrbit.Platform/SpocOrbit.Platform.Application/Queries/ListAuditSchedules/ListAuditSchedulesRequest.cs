using MediatR;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Queries.ListAuditSchedules;

/// <summary>DG-ON-013 F2.3/F2.9: audit schedules of one website, or of every website of the organization when <see cref="WebsiteId"/> is empty (monitoring view).</summary>
public class ListAuditSchedulesRequest : IRequest<ApiResponse<PagedResult<AuditScheduleDto>>>
{
    public Guid? WebsiteId { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
