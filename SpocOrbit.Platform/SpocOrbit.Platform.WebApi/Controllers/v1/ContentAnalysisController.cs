using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.RunContentAnalysis;
using SpocOrbit.Platform.Application.Commands.UpdateContentIssueStatus;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Queries.ExportContentAnalysis;
using SpocOrbit.Platform.Application.Queries.GetContentIssue;
using SpocOrbit.Platform.Application.Queries.GetContentIssueEvidence;
using SpocOrbit.Platform.Application.Queries.GetContentSummary;
using SpocOrbit.Platform.Application.Queries.ListContentIssueHistory;
using SpocOrbit.Platform.Application.Queries.ListContentIssuePages;
using SpocOrbit.Platform.Application.Queries.ListContentIssues;
using SpocOrbit.Platform.Application.Queries.ListContentPages;
using SpocOrbit.Platform.Application.Queries.ListContentSimilarity;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Content Quality and Page Relevance analysis (DG-ON-006), nested under the website and audit like the other On-Page endpoints. An "audit" is a crawl
/// job (<c>auditId</c> = crawl job id). Tenant-scoped: the website and audit must belong to the caller's organization (404 otherwise). The run endpoint
/// queues work for the background worker; every read returns the audit's own analysis snapshot. Similarity results are candidates for review.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/audits/{auditId:guid}/content-quality")]
[Authorize]
public sealed class ContentAnalysisController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of the status update.</summary>
    public sealed record UpdateStatusBody(string Status);

    /// <summary>Queues (or re-queues) the analysis of the audit's stored page facts. 202 with the run; a run already queued or running is returned
    /// unchanged (<c>alreadyInProgress</c>). 409 if the audit is not completed or has no extracted main content.</summary>
    [HttpPost("run")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Run(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Accepted(await Mediator.Send(new RunContentAnalysisRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Dashboard metrics, issue breakdowns, quality distribution and key insights ("NotEvaluated" when the audit has no analysis).</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetContentSummaryRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Server-side paged analyzed pages with search, status/page-type/issue-state filters and sorting.</summary>
    [HttpGet("pages")]
    public async Task<IActionResult> Pages(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? pageType,
        [FromQuery] string? issueState,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListContentPagesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            Status = status,
            PageType = pageType,
            IssueState = issueState,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Similarity candidates (identical and near-identical pages) with primary and similar URLs and scores. Candidates for review, not penalties.</summary>
    [HttpGet("similarity")]
    public async Task<IActionResult> Similarity(Guid websiteId, Guid auditId, [FromQuery] string? search, [FromQuery] double? minScore, [FromQuery] string? kind,
        CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListContentSimilarityRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            MinScore = minScore,
            Kind = kind,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Content issues (one row per rule) with search, severity/status/category/rule filters, sorting and paging.</summary>
    [HttpGet("issues")]
    public async Task<IActionResult> Issues(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? severity,
        [FromQuery] string? status,
        [FromQuery] string? category,
        [FromQuery] string? ruleCode,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListContentIssuesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            Severity = severity,
            Status = status,
            Category = category,
            RuleCode = ruleCode,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Action Detail data of one issue: summary, example, recommendation and history.</summary>
    [HttpGet("issues/{issueId:guid}")]
    public async Task<IActionResult> Issue(Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetContentIssueRequest { WebsiteId = websiteId, AuditId = auditId, IssueId = issueId }, ct).ConfigureAwait(false));

    /// <summary>Paged affected pages (with evidence) of one issue.</summary>
    [HttpGet("issues/{issueId:guid}/pages")]
    public async Task<IActionResult> IssuePages(Guid websiteId, Guid auditId, Guid issueId, [FromQuery] string? search, CancellationToken ct,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListContentIssuePagesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            IssueId = issueId,
            Search = search,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Evidence and matched content excerpts of one issue.</summary>
    [HttpGet("issues/{issueId:guid}/evidence")]
    public async Task<IActionResult> IssueEvidence(Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetContentIssueEvidenceRequest { WebsiteId = websiteId, AuditId = auditId, IssueId = issueId }, ct).ConfigureAwait(false));

    /// <summary>Per-audit history of one issue.</summary>
    [HttpGet("issues/{issueId:guid}/history")]
    public async Task<IActionResult> IssueHistory(Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListContentIssueHistoryRequest { WebsiteId = websiteId, AuditId = auditId, IssueId = issueId }, ct).ConfigureAwait(false));

    /// <summary>Sets the unified status of the issue's rule (Open, InReview, Accepted, Ignored, Fixed) or, GAP-34, IgnoredThisRun for this audit only
    /// (organization members and above). Resolved is rejected: it only follows a passed verification.</summary>
    [HttpPatch("issues/{issueId:guid}/status")]
    [HttpPut("issues/{issueId:guid}/status")] // the web client sends PUT
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateStatus(Guid websiteId, Guid auditId, Guid issueId, [FromBody] UpdateStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateContentIssueStatusRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            IssueId = issueId,
            Status = body.Status
        }, ct).ConfigureAwait(false));

    /// <summary>Streams a CSV of the filtered pages (<c>scope=pages</c>, default) or issues (<c>scope=issues</c>) with the same filters as the lists.</summary>
    [HttpGet("export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Export(
        Guid websiteId,
        Guid auditId,
        CancellationToken ct,
        [FromQuery] string scope = ContentExportScopes.Pages,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] string? pageType = null,
        [FromQuery] string? issueState = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? category = null,
        [FromQuery] string? ruleCode = null)
    {
        var export = await Mediator.Send(new ExportContentAnalysisRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Scope = scope,
            Search = search,
            Status = status,
            PageType = pageType,
            IssueState = issueState,
            Severity = severity,
            Category = category,
            RuleCode = ruleCode
        }, ct).ConfigureAwait(false);
        return new CsvStreamResult(export.FileName, export.WriteAsync);
    }
}
