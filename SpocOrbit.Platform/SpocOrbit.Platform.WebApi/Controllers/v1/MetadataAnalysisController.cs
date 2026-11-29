using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.RunMetadataAnalysis;
using SpocOrbit.Platform.Application.Commands.UpdateMetadataIssueStatus;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Queries.ExportMetadataAnalysis;
using SpocOrbit.Platform.Application.Queries.GetMetadataIssue;
using SpocOrbit.Platform.Application.Queries.GetMetadataSummary;
using SpocOrbit.Platform.Application.Queries.ListMetadataIssuePages;
using SpocOrbit.Platform.Application.Queries.ListMetadataIssues;
using SpocOrbit.Platform.Application.Queries.ListMetadataPages;
using SpocOrbit.Platform.Application.Queries.ListMetadataRecommendations;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Metadata and Heading analysis (DG-ON-005), nested under the website and audit like the other On-Page endpoints. An "audit" is a crawl job
/// (<c>auditId</c> = crawl job id). Tenant-scoped: the website and audit must belong to the caller's organization (404 otherwise). The run
/// endpoint queues work for the background worker; every read returns the audit's own analysis snapshot.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/audits/{auditId:guid}/metadata-analysis")]
[Authorize]
public sealed class MetadataAnalysisController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Queues (or re-queues) the analysis of the audit's stored page facts. 202 with the run; a run already queued or running is returned
    /// unchanged (<c>alreadyInProgress</c>). 409 if the audit is not completed or has no extracted facts.</summary>
    [HttpPost("run")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Run(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Accepted(await Mediator.Send(new RunMetadataAnalysisRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Dashboard metrics, issue breakdowns and key insights ("NotEvaluated" when the audit has no analysis).</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMetadataSummaryRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Server-side paged pages with search, status/indexability/issue-category/content-type filters and sorting.</summary>
    [HttpGet("pages")]
    public async Task<IActionResult> Pages(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? indexability,
        [FromQuery] string? issueCategory,
        [FromQuery] string? contentType,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListMetadataPagesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            Status = status,
            Indexability = indexability,
            IssueCategory = issueCategory,
            ContentType = contentType,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Metadata and heading issues (one row per rule). <c>issueType</c> All, Metadata or Heading selects the tab.</summary>
    [HttpGet("issues")]
    public async Task<IActionResult> Issues(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? severity,
        [FromQuery] string? status,
        [FromQuery] string? category,
        [FromQuery] string? issueType,
        [FromQuery] string? ruleCode,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListMetadataIssuesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            Severity = severity,
            Status = status,
            Category = category,
            IssueType = issueType,
            RuleCode = ruleCode,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Action Detail data of one issue: summary, example/evidence, recommendation and history.</summary>
    [HttpGet("issues/{issueId:guid}")]
    public async Task<IActionResult> Issue(Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetMetadataIssueRequest { WebsiteId = websiteId, AuditId = auditId, IssueId = issueId }, ct).ConfigureAwait(false));

    /// <summary>Body of the status update.</summary>
    public sealed record UpdateMetadataStatusBody(string Status);

    /// <summary>GAP-24: sets the GAP-18 unified status of the issue's rule across the website (Open, InReview, Accepted, Ignored, Fixed) or IgnoredThisRun for this
    /// audit only. Resolved is never accepted (422); a rule with nothing affected is a 409.</summary>
    [HttpPatch("issues/{issueId:guid}/status")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateStatus(Guid websiteId, Guid auditId, Guid issueId, [FromBody] UpdateMetadataStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateMetadataIssueStatusRequest { WebsiteId = websiteId, AuditId = auditId, IssueId = issueId, Status = body.Status }, ct)
            .ConfigureAwait(false));

    /// <summary>Paged affected pages (with evidence) of one issue.</summary>
    [HttpGet("issues/{issueId:guid}/pages")]
    public async Task<IActionResult> IssuePages(Guid websiteId, Guid auditId, Guid issueId, [FromQuery] string? search, [FromQuery] string? indexability,
        CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListMetadataIssuePagesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            IssueId = issueId,
            Search = search,
            Indexability = indexability,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Recommendations of the audit's open issues, grouped by issue type, with affected-page counts.</summary>
    [HttpGet("recommendations")]
    public async Task<IActionResult> Recommendations(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListMetadataRecommendationsRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Streams a CSV of the filtered pages (<c>scope=pages</c>, default) or issues (<c>scope=issues</c>) with the same filters as the lists.</summary>
    [HttpGet("export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Export(
        Guid websiteId,
        Guid auditId,
        CancellationToken ct,
        [FromQuery] string scope = MetadataExportScopes.Pages,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        [FromQuery] string? indexability = null,
        [FromQuery] string? issueCategory = null,
        [FromQuery] string? contentType = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? category = null,
        [FromQuery] string? issueType = null,
        [FromQuery] string? ruleCode = null) =>
        new CsvStreamResult(await Mediator.Send(new ExportMetadataAnalysisRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Scope = scope,
            Search = search,
            Status = status,
            Indexability = indexability,
            IssueCategory = issueCategory,
            ContentType = contentType,
            Severity = severity,
            Category = category,
            IssueType = issueType,
            RuleCode = ruleCode
        }, ct).ConfigureAwait(false));
}
