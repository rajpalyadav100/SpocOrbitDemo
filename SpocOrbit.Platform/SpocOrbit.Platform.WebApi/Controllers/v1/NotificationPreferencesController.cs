using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.UpdateNotificationPreference;
using SpocOrbit.Platform.Application.Queries.GetNotificationPreference;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Per-user notification preferences (DG-MON-002). Always scoped to the authenticated
/// caller — there is no route parameter for a user id, so a member can never read or change another
/// member's preferences.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/notification-preferences")]
[Authorize]
public sealed class NotificationPreferencesController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetNotificationPreferenceRequest(), ct).ConfigureAwait(false));

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateNotificationPreferenceRequest body, CancellationToken ct) =>
        Ok(await Mediator.Send(body, ct).ConfigureAwait(false));
}
