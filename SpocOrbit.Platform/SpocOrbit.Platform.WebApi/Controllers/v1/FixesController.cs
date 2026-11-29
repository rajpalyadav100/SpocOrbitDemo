using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.ClearReviewMark;
using SpocOrbit.Platform.Application.Commands.RecordFixAction;
using SpocOrbit.Platform.Application.Commands.RecordFixCopy;
using SpocOrbit.Platform.Application.Commands.UpsertReviewMark;
using SpocOrbit.Platform.Application.Models.BaseResponse;
using SpocOrbit.Platform.Application.Models.Fixes;
using SpocOrbit.Platform.Application.Queries.GetFixActivity;
using SpocOrbit.Platform.Application.Queries.GetFixRecommendation;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Fix Center (DG-FIX-001 / BE-FIX-001): confidence-rated, suggested fixes for a problem, plus review marks, copy
/// events and activity. IMPORTANT: this API only ever suggests. It never writes to, deploys to, or otherwise modifies a
/// customer's website — there is no "apply" endpoint anywhere in this controller or the services behind it, by design
/// (ticket cloud task: "no production source changes from the cloud service without explicit integration/approval").</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[Authorize]
public sealed class FixesController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Returns the suggested fix for this problem, generating it on first request (or when the template or the
    /// evidence changed). Includes a 0-100 confidence score with its factors and whether a person must review it.</summary>
    [HttpGet("problems/{source}/{findingId:guid}/fix")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> GetFix(ProblemSource source, Guid findingId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetFixRecommendationRequest { Source = source, FindingId = findingId }, ct)
            .ConfigureAwait(false));

    /// <summary>Legacy (v1) action endpoint: records Copied/MarkedForReview/Dismissed/Viewed against a fix. New clients use the
    /// copy-event and review-mark endpoints below.</summary>
    [HttpPost("fixes/{fixId:guid}/actions")]
    public async Task<IActionResult> RecordAction(Guid fixId, [FromBody] RecordFixActionBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new RecordFixActionRequest { FixId = fixId, Action = body.Action, Metadata = body.Metadata }, ct)
            .ConfigureAwait(false));

    /// <summary>Records that the caller copied a code example (audited without the code; de-duplicated per minute).</summary>
    [HttpPost("problems/{source}/{findingId:guid}/fix/copy-events")]
    [EnableRateLimiting("fix-copy")]
    public async Task<IActionResult> RecordCopy(ProblemSource source, Guid findingId, [FromBody] RecordFixCopyBody body, CancellationToken ct)
    {
        await Mediator.Send(new RecordFixCopyRequest
        {
            Source = source, FindingId = findingId, RecommendationId = body.RecommendationId, CodeExampleId = body.CodeExampleId
        }, ct).ConfigureAwait(false);
        return NoContent();
    }

    /// <summary>Marks the problem's fix for review (201), or returns/updates the existing mark (200). The mark is keyed by the
    /// problem's fingerprint, so it survives re-crawls. Updating needs the mark's ETag in <c>If-Match</c>.</summary>
    [HttpPut("problems/{source}/{findingId:guid}/review-mark")]
    public async Task<IActionResult> MarkForReview(ProblemSource source, Guid findingId, [FromBody] ReviewMarkBody body,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken ct)
    {
        var response = await Mediator.Send(new UpsertReviewMarkRequest
        {
            Source = source, FindingId = findingId, Note = body.Note, AssigneeUserId = body.AssigneeUserId, IfMatch = ifMatch
        }, ct).ConfigureAwait(false);

        var result = response.Payload!;
        Response.Headers.ETag = $"\"{result.Mark.ETag}\"";
        var body2 = ApiResponse<ReviewMarkDto>.Ok(result.Mark);
        return result.Created ? StatusCode(StatusCodes.Status201Created, body2) : Ok(body2);
    }

    /// <summary>Clears the active review mark (marker, assignee, Admin or Owner). Needs the current ETag in <c>If-Match</c>.</summary>
    [HttpDelete("problems/{source}/{findingId:guid}/review-mark")]
    public async Task<IActionResult> ClearReview(ProblemSource source, Guid findingId, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        await Mediator.Send(new ClearReviewMarkRequest { Source = source, FindingId = findingId, IfMatch = ifMatch }, ct).ConfigureAwait(false);
        return NoContent();
    }

    /// <summary>Audit events for this problem's fingerprint, newest first. Wording is server-generated and never contains note
    /// text or code.</summary>
    [HttpGet("problems/{source}/{findingId:guid}/fix/activity")]
    public async Task<IActionResult> Activity(ProblemSource source, Guid findingId, CancellationToken ct,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        Ok(await Mediator.Send(new GetFixActivityRequest { Source = source, FindingId = findingId, Page = page, PageSize = pageSize }, ct)
            .ConfigureAwait(false));
}

public sealed record RecordFixActionBody(FixAuditAction Action, string? Metadata = null);
public sealed record RecordFixCopyBody(Guid RecommendationId, string CodeExampleId);
public sealed record ReviewMarkBody(string? Note, Guid? AssigneeUserId);
