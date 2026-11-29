using Asp.Versioning;
using SpocOrbit.Platform.Application.Queries.GetCurrentPlan;
using SpocOrbit.Platform.Application.Queries.ListPlans;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Subscription plan catalog (DG-BILL-001). Thin controller: dispatches through MediatR.
/// The catalog is data-driven so plans/limits are configurable without code changes.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/plans")]
[Authorize]
public sealed class PlanController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>The active plan catalog with feature limits. FE-HOME-001: public so the signed-out homepage can show prices.</summary>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await Mediator.Send(new ListPlansRequest(), ct).ConfigureAwait(false));

    /// <summary>The plan currently in effect for the caller's active organization.</summary>
    [HttpGet("current")]
    public async Task<IActionResult> Current(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCurrentPlanRequest(), ct).ConfigureAwait(false));
}
