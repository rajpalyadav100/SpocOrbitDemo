using MediatR;
using SpocOrbit.Platform.Application.Models.AuditSchedule;
using SpocOrbit.Platform.Application.Models.BaseResponse;

namespace SpocOrbit.Platform.Application.Commands.CreateAuditSchedule;

/// <summary>DG-ON-013 F2.1: creates the website's recurring audit schedule (Daily, Weekly or Monthly, timezone-aware). One schedule per website; the owner is the caller.</summary>
/// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
public class CreateAuditScheduleRequest : IRequest<ApiResponse<AuditScheduleDto>>
{
    public Guid WebsiteId { get; set; }
    public string? Name { get; set; }
    public string Frequency { get; set; } = "";
    public string? Timezone { get; set; }
    public int? DayOfWeek { get; set; }
    /// <summary>GAP-30: day of month (1-28), required for Monthly.</summary>
    public int? DayOfMonth { get; set; }
    public string? TimeOfDay { get; set; }
    public string? PageScope { get; set; }
    public List<string>? SelectedPages { get; set; }
}
