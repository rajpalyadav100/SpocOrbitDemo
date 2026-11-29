using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.ArchiveAuditSchedule;
using SpocOrbit.Platform.Application.Commands.CreateAuditSchedule;
using SpocOrbit.Platform.Application.Commands.SetAuditScheduleStatus;
using SpocOrbit.Platform.Application.Commands.UpdateAuditSchedule;
using SpocOrbit.Platform.Application.Queries.GetAuditSchedule;
using SpocOrbit.Platform.Application.Queries.ListAuditScheduleExecutions;
using SpocOrbit.Platform.Application.Queries.ListAuditSchedules;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Body of create/update schedule calls. GAP-30: <c>DayOfMonth</c> (1-28) is required for Monthly.</summary>
public sealed record AuditScheduleBody(string? Name, string Frequency, string? Timezone, int? DayOfWeek, string? TimeOfDay,
    string? PageScope, List<string>? SelectedPages, int? DayOfMonth = null);

/// <summary>Body of the enable/disable call.</summary>
public sealed record AuditScheduleStatusBody(string Status);

/// <summary>
/// DG-ON-013 Flow 2: recurring audit schedules (website-scoped, per the repo convention). Configuration only: execution stays with
/// the existing crawl scheduler worker. Writes need OrgMember; the tenant always comes from the JWT.
/// GAP-09: the GET routes are the read model of the Schedules page; the write routes are deprecated in favour of PUT crawl-settings.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[Authorize]
public sealed class AuditSchedulesController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Schedules of every website of the organization (enabled/disabled/failed monitoring view).</summary>
    [HttpGet("audit-schedules")]
    public async Task<IActionResult> ListAll([FromQuery] string? status, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditSchedulesRequest { Status = status, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize }, ct).ConfigureAwait(false));

    [HttpGet("websites/{websiteId:guid}/audit-schedules")]
    public async Task<IActionResult> List(Guid websiteId, [FromQuery] string? status, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditSchedulesRequest { WebsiteId = websiteId, Status = status, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize }, ct).ConfigureAwait(false));

    /// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
    [HttpPost("websites/{websiteId:guid}/audit-schedules")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Create(Guid websiteId, [FromBody] AuditScheduleBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new CreateAuditScheduleRequest
        {
            WebsiteId = websiteId, Name = body.Name, Frequency = body.Frequency, Timezone = body.Timezone, DayOfWeek = body.DayOfWeek,
            TimeOfDay = body.TimeOfDay, PageScope = body.PageScope, SelectedPages = body.SelectedPages, DayOfMonth = body.DayOfMonth
        }, ct).ConfigureAwait(false));

    [HttpGet("websites/{websiteId:guid}/audit-schedules/{scheduleId:guid}")]
    public async Task<IActionResult> Detail(Guid websiteId, Guid scheduleId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAuditScheduleRequest { WebsiteId = websiteId, ScheduleId = scheduleId }, ct).ConfigureAwait(false));

    /// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
    [HttpPut("websites/{websiteId:guid}/audit-schedules/{scheduleId:guid}")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Update(Guid websiteId, Guid scheduleId, [FromBody] AuditScheduleBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateAuditScheduleRequest
        {
            WebsiteId = websiteId, ScheduleId = scheduleId, Name = body.Name, Frequency = body.Frequency, Timezone = body.Timezone,
            DayOfWeek = body.DayOfWeek, TimeOfDay = body.TimeOfDay, PageScope = body.PageScope, SelectedPages = body.SelectedPages,
            DayOfMonth = body.DayOfMonth
        }, ct).ConfigureAwait(false));

    /// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
    [HttpPatch("websites/{websiteId:guid}/audit-schedules/{scheduleId:guid}/status")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> SetStatus(Guid websiteId, Guid scheduleId, [FromBody] AuditScheduleStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new SetAuditScheduleStatusRequest { WebsiteId = websiteId, ScheduleId = scheduleId, Status = body.Status }, ct).ConfigureAwait(false));

    /// <summary>Archives the schedule (it is never executed again; its executions stay in history).</summary>
    /// <remarks>Deprecated (GAP-09): use PUT websites/{id}/crawl-settings. Kept working on the same schedule row with the same rules.</remarks>
    [HttpDelete("websites/{websiteId:guid}/audit-schedules/{scheduleId:guid}")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Archive(Guid websiteId, Guid scheduleId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ArchiveAuditScheduleRequest { WebsiteId = websiteId, ScheduleId = scheduleId }, ct).ConfigureAwait(false));

    [HttpGet("websites/{websiteId:guid}/audit-schedules/{scheduleId:guid}/executions")]
    public async Task<IActionResult> Executions(Guid websiteId, Guid scheduleId, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditScheduleExecutionsRequest
        {
            WebsiteId = websiteId, ScheduleId = scheduleId, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize
        }, ct).ConfigureAwait(false));
}
