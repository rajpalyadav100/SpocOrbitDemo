using Asp.Versioning;
using SpocOrbit.Platform.Application.Queries.GetUsage;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Usage &amp; entitlement snapshot for the active organization (DG-BILL-002).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/usage")]
[Authorize]
public sealed class UsageController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Current usage and remaining quota per metered feature.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetUsageRequest(), ct).ConfigureAwait(false));
}
