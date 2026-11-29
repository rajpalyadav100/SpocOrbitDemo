using Asp.Versioning;
using SpocOrbit.Platform.Application.Queries.GetOnPageUsage;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>GAP-14: On-Page usage against the plan limits for the active organization.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/onpage/usage")]
[Authorize]
public sealed class OnPageUsageController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Usage, limit, remaining quota, period and next reset per On-Page metered feature.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageUsageRequest(), ct).ConfigureAwait(false));
}
