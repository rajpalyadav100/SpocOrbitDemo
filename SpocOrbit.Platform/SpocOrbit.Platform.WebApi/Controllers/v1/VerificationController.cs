using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.RequestVerification;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Verification;
using SpocOrbit.Platform.Application.Queries.GetVerificationRun;
using SpocOrbit.Platform.Application.Queries.GetVerificationSupport;
using SpocOrbit.Platform.Application.Queries.ListVerificationHistory;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Fix Verification (DG-FIX-002 / BE-FIX-002). A request queues an asynchronous re-check of the rule against the live
/// page; the background runner finishes it and, only on a pass, resolves the problem. Status endpoints refuse <c>Resolved</c>
/// (409 FIX.VERIFICATION_REQUIRED), so this is the only way a problem becomes Resolved.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[Authorize]
public sealed class VerificationController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Queues a verification. Requires an <c>Idempotency-Key</c> header (max 64 characters): 202 + Location for a new run,
    /// 200 when the key was already used (replay) or the problem already has an active run (<c>alreadyRunning</c>).</summary>
    [HttpPost("problems/{source}/{findingId:guid}/verifications")]
    [EnableRateLimiting("verification-request")]
    public async Task<IActionResult> Request(ProblemSource source, Guid findingId,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        AsRequestResult(await Mediator.Send(
            new RequestVerificationRequest { Source = source, FindingId = findingId, IdempotencyKey = idempotencyKey }, ct)
            .ConfigureAwait(false));

    /// <summary>Deprecated (v1 name). Same as <see cref="Request"/> with a server-generated key; it no longer returns the result
    /// inline — poll the returned run instead.</summary>
    [HttpPost("problems/{source}/{findingId:guid}/verify")]
    [EnableRateLimiting("verification-request")]
    public async Task<IActionResult> Verify(ProblemSource source, Guid findingId, CancellationToken ct)
    {
        Response.Headers["Deprecation"] = "true";
        return AsRequestResult(await Mediator.Send(
            new RequestVerificationRequest { Source = source, FindingId = findingId, IdempotencyKey = $"legacy-{Guid.NewGuid():N}" }, ct)
            .ConfigureAwait(false));
    }

    /// <summary>The verification runs of a problem, newest first.</summary>
    [HttpGet("problems/{source}/{findingId:guid}/verifications")]
    public async Task<IActionResult> History(ProblemSource source, Guid findingId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = PlatformDefaults.DefaultPageSize, CancellationToken ct = default) =>
        Ok(await Mediator.Send(new ListVerificationHistoryRequest { Source = source, FindingId = findingId, Page = page, PageSize = pageSize }, ct)
            .ConfigureAwait(false));

    /// <summary>Whether the problem can be verified now, and why not when it can't.</summary>
    [HttpGet("problems/{source}/{findingId:guid}/verification-support")]
    public async Task<IActionResult> Support(ProblemSource source, Guid findingId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetVerificationSupportRequest { Source = source, FindingId = findingId }, ct).ConfigureAwait(false));

    /// <summary>One run: poll until <c>status</c> is Completed or Expired.</summary>
    [HttpGet("verifications/{runId:guid}")]
    public async Task<IActionResult> GetRun(Guid runId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetVerificationRunRequest { RunId = runId }, ct).ConfigureAwait(false));

    private IActionResult AsRequestResult(ApiResponse<VerificationRequestResultDto> response)
    {
        var result = response.Payload!;
        if (result.Replayed || result.AlreadyRunning)
            return Ok(response);

        Response.Headers.Location = result.StatusUrl;
        return StatusCode(StatusCodes.Status202Accepted, response);
    }
}
