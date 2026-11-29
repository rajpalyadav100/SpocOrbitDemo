using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.RunLinksImagesAnalysis;
using SpocOrbit.Platform.Application.Commands.UpdateLinksImagesIssueStatus;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Queries.ExportLinksImages;
using SpocOrbit.Platform.Application.Queries.GetLinksImagesIssue;
using SpocOrbit.Platform.Application.Queries.GetLinksImagesSummary;
using SpocOrbit.Platform.Application.Queries.ListLinksImagesImages;
using SpocOrbit.Platform.Application.Queries.ListLinksImagesInternalLinks;
using SpocOrbit.Platform.Application.Queries.ListLinksImagesIssues;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Internal Link and Image analysis (DG-ON-007), nested under the website and audit like the other On-Page endpoints. An "audit" is a crawl job
/// (<c>auditId</c> = crawl job id). Tenant-scoped: the website and audit must belong to the caller's organization (404 otherwise). The run endpoint queues
/// work for the background worker; every read returns the audit's own analysis. Orphan pages are candidates, not confirmed orphans.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/audits/{auditId:guid}/links-images")]
[Authorize]
public sealed class LinksImagesController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of the status update.</summary>
    public sealed record UpdateLinksImagesStatusBody(string Status);

    /// <summary>Queues (or re-queues) the analysis of the audit's stored page facts. 202 with the run; a run already queued or running is returned unchanged
    /// (<c>alreadyInProgress</c>). 409 if the audit is not completed or has no extracted page facts.</summary>
    [HttpPost("run")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Run(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Accepted(await Mediator.Send(new RunLinksImagesAnalysisRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Dashboard totals, issue and link distributions, key insights and crawl coverage ("NotEvaluated" when the audit has no analysis).</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetLinksImagesSummaryRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Link and image issues (one row per rule) with type/search/status/severity/category/rule filters, sorting and paging.</summary>
    [HttpGet("issues")]
    public async Task<IActionResult> Issues(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? type,
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? severity,
        [FromQuery] string? category,
        [FromQuery] string? ruleCode,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListLinksImagesIssuesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Type = type,
            Search = search,
            Status = status,
            Severity = severity,
            Category = category,
            RuleCode = ruleCode,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Link occurrences with source/target URL and anchor search, link type, HTTP status and redirect filters, incoming/outgoing counts, sorting and paging.</summary>
    [HttpGet("internal-links")]
    public async Task<IActionResult> InternalLinks(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? linkType,
        [FromQuery] string? status,
        [FromQuery] bool? redirecting,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListLinksImagesInternalLinksRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            LinkType = linkType,
            Status = status,
            Redirecting = redirecting,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Image occurrences with image URL/referring page search, alt-text status, format, size, validation-status and issue filters, sorting and paging.</summary>
    [HttpGet("images")]
    public async Task<IActionResult> Images(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? altStatus,
        [FromQuery] string? format,
        [FromQuery] long? minBytes,
        [FromQuery] long? maxBytes,
        [FromQuery] string? validationStatus,
        [FromQuery] string? issue,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListLinksImagesImagesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            AltStatus = altStatus,
            Format = format,
            MinBytes = minBytes,
            MaxBytes = maxBytes,
            ValidationStatus = validationStatus,
            Issue = issue,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Action Detail data of one issue: summary, rule version, affected pages with evidence, HTTP/redirect/image information, recommendation, audit context and history.</summary>
    [HttpGet("issues/{issueId:guid}")]
    public async Task<IActionResult> Issue(Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetLinksImagesIssueRequest { WebsiteId = websiteId, AuditId = auditId, IssueId = issueId }, ct).ConfigureAwait(false));

    /// <summary>Sets the issue to Open or Ignored (website-wide), or IgnoredThisRun or Fixed (unverified, this audit only; GAP-10). Organization members and above. Resolved is rejected: it only follows a passed verification.</summary>
    [HttpPatch("issues/{issueId:guid}/status")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateStatus(Guid websiteId, Guid auditId, Guid issueId, [FromBody] UpdateLinksImagesStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateLinksImagesIssueStatusRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            IssueId = issueId,
            Status = body.Status
        }, ct).ConfigureAwait(false));

    /// <summary>Streams a CSV of the filtered issues (<c>scope=issues</c>, default), links (<c>scope=links</c>) or images (<c>scope=images</c>) with the same filters as the lists.</summary>
    [HttpGet("export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Export(
        Guid websiteId,
        Guid auditId,
        CancellationToken ct,
        [FromQuery] string scope = LinksImagesExportScopes.Issues,
        [FromQuery] string? search = null,
        [FromQuery] string? type = null,
        [FromQuery] string? status = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? category = null,
        [FromQuery] string? ruleCode = null,
        [FromQuery] string? linkType = null,
        [FromQuery] bool? redirecting = null,
        [FromQuery] string? altStatus = null,
        [FromQuery] string? format = null,
        [FromQuery] long? minBytes = null,
        [FromQuery] long? maxBytes = null,
        [FromQuery] string? validationStatus = null,
        [FromQuery] string? issue = null)
    {
        var export = await Mediator.Send(new ExportLinksImagesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Scope = scope,
            Search = search,
            Type = type,
            Status = status,
            Severity = severity,
            Category = category,
            RuleCode = ruleCode,
            LinkType = linkType,
            Redirecting = redirecting,
            AltStatus = altStatus,
            Format = format,
            MinBytes = minBytes,
            MaxBytes = maxBytes,
            ValidationStatus = validationStatus,
            Issue = issue
        }, ct).ConfigureAwait(false);
        return new CsvStreamResult(export.FileName, export.WriteAsync);
    }
}
