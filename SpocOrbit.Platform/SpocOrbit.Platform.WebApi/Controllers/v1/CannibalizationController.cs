using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SpocOrbit.Platform.Application.Commands.CreateCannibalizationFixTask;
using SpocOrbit.Platform.Application.Commands.RunCannibalizationAnalysis;
using SpocOrbit.Platform.Application.Commands.UpdateCannibalizationStatus;
using SpocOrbit.Platform.Application.Queries.GetCannibalizationCandidate;
using SpocOrbit.Platform.Application.Queries.GetCannibalizationEvidence;
using SpocOrbit.Platform.Application.Queries.ListCannibalizationCandidates;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Potential keyword cannibalization candidates (BE-ON-010). Tenant-scoped: the website must belong to the caller's organization (404 otherwise). Every
/// result is a heuristic CANDIDATE for review, never a confirmed problem; recommendations are advisory and nothing on the website (content, canonicals,
/// pages) is ever changed. The analyze endpoint queues work for the background worker.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/cannibalization")]
[Authorize]
public sealed class CannibalizationController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of the analyze call: the audit (crawl job) to analyze.</summary>
    public sealed record AnalyzeBody(Guid AuditId);

    /// <summary>Body of the status update: a status and/or review notes.</summary>
    public sealed record UpdateCannibalizationStatusBody(string? Status, string? Notes);

    /// <summary>Body of the fix-task call.</summary>
    public sealed record FixTaskBody(string? Note, Guid? AssigneeUserId);

    /// <summary>Queues the analysis of a completed audit. 202 with the run; a run already queued or running is returned unchanged
    /// (<c>alreadyInProgress</c>). 409 if the audit is not completed.</summary>
    [HttpPost("analyze")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Analyze(Guid websiteId, [FromBody] AnalyzeBody body, CancellationToken ct) =>
        Accepted(await Mediator.Send(new RunCannibalizationAnalysisRequest { WebsiteId = websiteId, AuditId = body.AuditId }, ct).ConfigureAwait(false));

    /// <summary>Server-side paged candidates with search, status (default: not Resolved), intent, impact and similarity-range filters and sorting.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        Guid websiteId,
        [FromQuery] Guid? auditId,
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? intent,
        [FromQuery] string? impact,
        [FromQuery] double? minSimilarity,
        [FromQuery] double? maxSimilarity,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListCannibalizationCandidatesRequest
        {
            WebsiteId = websiteId, AuditId = auditId, Search = search, Status = status, Intent = intent, Impact = impact, MinSimilarity = minSimilarity,
            MaxSimilarity = maxSimilarity, SortBy = sortBy, SortDirection = sortDirection, Page = pageNumber, PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Candidate detail: evidence, recommendations and review history.</summary>
    [HttpGet("{candidateId:guid}")]
    public async Task<IActionResult> Get(Guid websiteId, Guid candidateId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCannibalizationCandidateRequest { WebsiteId = websiteId, CandidateId = candidateId }, ct).ConfigureAwait(false));

    /// <summary>Comparison evidence: signals, competing pages, content similarity, advisory recommendations and heuristic limitations.</summary>
    [HttpGet("{candidateId:guid}/evidence")]
    public async Task<IActionResult> Evidence(Guid websiteId, Guid candidateId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCannibalizationEvidenceRequest { WebsiteId = websiteId, CandidateId = candidateId }, ct).ConfigureAwait(false));

    /// <summary>Moves a candidate through its review lifecycle and/or updates the review notes. 409 for an invalid transition.</summary>
    [HttpPatch("{candidateId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid websiteId, Guid candidateId, [FromBody] UpdateCannibalizationStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateCannibalizationStatusRequest
        {
            WebsiteId = websiteId, CandidateId = candidateId, Status = body.Status, Notes = body.Notes
        }, ct).ConfigureAwait(false));

    /// <summary>Creates (idempotently) the Fix Center review item for the candidate. Advisory only.</summary>
    [HttpPost("{candidateId:guid}/fix-task")]
    public async Task<IActionResult> CreateFixTask(Guid websiteId, Guid candidateId, [FromBody] FixTaskBody? body, CancellationToken ct) =>
        Ok(await Mediator.Send(new CreateCannibalizationFixTaskRequest
        {
            WebsiteId = websiteId, CandidateId = candidateId, Note = body?.Note, AssigneeUserId = body?.AssigneeUserId
        }, ct).ConfigureAwait(false));
}
