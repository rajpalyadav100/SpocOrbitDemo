using Asp.Versioning;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Queries.Ping;
using SpocOrbit.Platform.WebApi.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Anonymous smoke-test endpoint proving controllers → MediatR → handler are wired up.</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/ping")]
public sealed class PingController : BaseAnonymousController
{
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PingResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] string? name, CancellationToken cancellationToken)
    {
        var result = await Mediator.Send(new PingQuery(name), cancellationToken).ConfigureAwait(false);
        return Ok(result);
    }
}
