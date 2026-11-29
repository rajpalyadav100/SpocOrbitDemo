using Asp.Versioning;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Queries.GetSystemStatus;
using Microsoft.AspNetCore.Mvc;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>FE-MNT-001: anonymous system endpoints the SPA reads before sign-in (maintenance status).</summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/system")]
public sealed class SystemController : BaseAnonymousController
{
    /// <summary>Current maintenance window and server time. Always 200; maintenance off unless the "Maintenance" section enables it.</summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(ApiResponse<SystemStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Status(CancellationToken cancellationToken) =>
        Ok(await Mediator.Send(new GetSystemStatusQuery(), cancellationToken).ConfigureAwait(false));
}
