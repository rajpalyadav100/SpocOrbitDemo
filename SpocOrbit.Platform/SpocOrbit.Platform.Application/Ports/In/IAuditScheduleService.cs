using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditSchedule;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-013 F2.1/F2.3/F2.9: recurring audit schedule management on top of the existing scheduler. Tenant and website scoped.</summary>
public interface IAuditScheduleService
{
    /// <summary><paramref name="websiteId"/> null lists every website of the organization (monitoring view).</summary>
    Task<PagedResult<AuditScheduleDto>> ListAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<AuditScheduleDto> GetAsync(Guid organizationId, Guid? websiteId, Guid scheduleId, CancellationToken ct = default);
    /// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
    Task<AuditScheduleDto> CreateAsync(Guid organizationId, Guid userId, Guid websiteId, AuditScheduleInput input, CancellationToken ct = default);
    /// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
    Task<AuditScheduleDto> UpdateAsync(Guid organizationId, Guid userId, Guid websiteId, Guid scheduleId, AuditScheduleInput input, CancellationToken ct = default);
    /// <summary>Active or Disabled only; archiving is <see cref="ArchiveAsync"/>.</summary>
    /// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
    Task<AuditScheduleDto> SetStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid scheduleId, string status, CancellationToken ct = default);
    /// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
    Task ArchiveAsync(Guid organizationId, Guid userId, Guid websiteId, Guid scheduleId, CancellationToken ct = default);
    Task<PagedResult<AuditScheduleExecutionDto>> ListExecutionsAsync(Guid organizationId, Guid websiteId, Guid scheduleId, int page, int pageSize, CancellationToken ct = default);
}
