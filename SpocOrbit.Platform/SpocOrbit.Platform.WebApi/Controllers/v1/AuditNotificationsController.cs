using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.UpdateAuditNotificationPreferences;
using SpocOrbit.Platform.Application.Queries.GetAuditNotificationPreferences;
using SpocOrbit.Platform.Application.Queries.ListAuditNotificationHistory;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// DG-ON-013 Flow 2: audit notification preferences (the caller's own, stored on the existing notification preferences) and delivery
/// history. There is no user id in any route, so a member can never read or change another member's preferences.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/audit-notifications")]
[Authorize]
public sealed class AuditNotificationsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    [HttpGet("preferences")]
    [HttpGet("~/api/v{version:apiVersion}/websites/{websiteId:guid}/audit-notifications/preferences")]
    public async Task<IActionResult> GetPreferences(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAuditNotificationPreferencesRequest(), ct).ConfigureAwait(false));

    [HttpPut("preferences")]
    [HttpPut("~/api/v{version:apiVersion}/websites/{websiteId:guid}/audit-notifications/preferences")]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdateAuditNotificationPreferencesRequest body, CancellationToken ct) =>
        Ok(await Mediator.Send(body, ct).ConfigureAwait(false));

    /// <summary>Delivery status and retry state of audit notifications; delivery details are operational, so administrators only.</summary>
    [HttpGet("history")]
    [HttpGet("~/api/v{version:apiVersion}/websites/{websiteId:guid}/audit-notifications/history")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> History(Guid? websiteId, [FromQuery] string? status, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditNotificationHistoryRequest
        {
            WebsiteId = websiteId, Status = status, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize
        }, ct).ConfigureAwait(false));
}
