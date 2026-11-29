using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.RunStructuredDataAnalysis;
using SpocOrbit.Platform.Application.Commands.UpdateStructuredDataIssueStatus;
using SpocOrbit.Platform.Application.Models.StructuredData;
using SpocOrbit.Platform.Application.Queries.ExportStructuredData;
using SpocOrbit.Platform.Application.Queries.GetStructuredDataEntity;
using SpocOrbit.Platform.Application.Queries.GetStructuredDataIssue;
using SpocOrbit.Platform.Application.Queries.GetStructuredDataSummary;
using SpocOrbit.Platform.Application.Queries.ListStructuredDataEntities;
using SpocOrbit.Platform.Application.Queries.ListStructuredDataIssues;
using SpocOrbit.Platform.Application.Queries.ListStructuredDataPages;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Structured Data detection and validation (BE-ON-009), nested under the website and audit like the other On-Page endpoints. An "audit" is a crawl job
/// (<c>auditId</c> = crawl job id). Tenant-scoped: the website and audit must belong to the caller's organization (404 otherwise). The run endpoint queues work for the
/// background worker; every read returns the audit's own analysis, and <c>export</c> streams the filtered issues or entities as CSV (GAP-07). Parsing status, validation status and rich-result eligibility are separate, and eligibility is
/// informational only (never a guarantee).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/audits/{auditId:guid}/structured-data")]
[Authorize]
public sealed class StructuredDataController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of the status update.</summary>
    public sealed record UpdateStructuredDataStatusBody(string Status);

    /// <summary>Queues (or re-queues) the analysis of the audit's stored page facts. 202 with the run; a run already queued or running is returned unchanged.
    /// 409 if the audit is not completed or has no extracted page facts.</summary>
    [HttpPost("run")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Run(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Accepted(await Mediator.Send(new RunStructuredDataAnalysisRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Dashboard totals, schema type and validation distribution, validator versions and insights ("NotEvaluated" when the audit has no analysis).</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetStructuredDataSummaryRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Issues (one row per SD rule and schema type) with search, rule, schema type, severity, status and page URL filters, sorting and paging.</summary>
    [HttpGet("issues")]
    public async Task<IActionResult> Issues(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? ruleCode,
        [FromQuery] string? schemaType,
        [FromQuery] string? severity,
        [FromQuery] string? status,
        [FromQuery] string? pageUrl,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListStructuredDataIssuesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            RuleCode = ruleCode,
            SchemaType = schemaType,
            Severity = severity,
            Status = status,
            PageUrl = pageUrl,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>One issue with evidence, source snippet, recommended correction, affected pages, rule/validator versions and history.</summary>
    [HttpGet("issues/{issueId:guid}")]
    public async Task<IActionResult> Issue(Guid websiteId, Guid auditId, Guid issueId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetStructuredDataIssueRequest { WebsiteId = websiteId, AuditId = auditId, IssueId = issueId }, ct).ConfigureAwait(false));

    /// <summary>Sets the issue to Open or Ignored (website-wide), or IgnoredThisRun or Fixed (unverified, this audit only; GAP-10). Resolved only follows a passed verification. Never changes the website's content.</summary>
    [HttpPatch("issues/{issueId:guid}/status")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateStatus(Guid websiteId, Guid auditId, Guid issueId, [FromBody] UpdateStructuredDataStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateStructuredDataIssueStatusRequest { WebsiteId = websiteId, AuditId = auditId, IssueId = issueId, Status = body.Status }, ct).ConfigureAwait(false));

    /// <summary>Pages with structured data: entity count, schema types, parsing/validation status, issue count and last crawled time.</summary>
    [HttpGet("pages")]
    public async Task<IActionResult> Pages(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? schemaType,
        [FromQuery] string? parsingStatus,
        [FromQuery] string? validationStatus,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListStructuredDataPagesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            SchemaType = schemaType,
            ParsingStatus = parsingStatus,
            ValidationStatus = validationStatus,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Detected schema entities with schema type, source format, parsing/validation status and validator version filters, sorting and paging.</summary>
    [HttpGet("entities")]
    public async Task<IActionResult> Entities(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? schemaType,
        [FromQuery] string? format,
        [FromQuery] string? parsingStatus,
        [FromQuery] string? validationStatus,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListStructuredDataEntitiesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            SchemaType = schemaType,
            Format = format,
            ParsingStatus = parsingStatus,
            ValidationStatus = validationStatus,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>One entity: normalized and original data, parsing result, property-level validation, errors/warnings, validation source/version and audit run.</summary>
    [HttpGet("entities/{entityId:guid}")]
    public async Task<IActionResult> Entity(Guid websiteId, Guid auditId, Guid entityId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetStructuredDataEntityRequest { WebsiteId = websiteId, AuditId = auditId, EntityId = entityId }, ct).ConfigureAwait(false));

    /// <summary>GAP-07: streams a CSV of the filtered issues (<c>scope=issues</c>, default) or schema entities (<c>scope=entities</c>), with the same filters and order
    /// as the lists (no paging: the whole filtered set). 409 for issues when the audit has no analysis.</summary>
    [HttpGet("export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Export(
        Guid websiteId,
        Guid auditId,
        CancellationToken ct,
        [FromQuery] string scope = StructuredDataExportScopes.Issues,
        [FromQuery] string? search = null,
        [FromQuery] string? schemaType = null,
        [FromQuery] string? ruleCode = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? status = null,
        [FromQuery] string? pageUrl = null,
        [FromQuery] string? format = null,
        [FromQuery] string? parsingStatus = null,
        [FromQuery] string? validationStatus = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var export = await Mediator.Send(new ExportStructuredDataRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Scope = scope,
            Search = search,
            SchemaType = schemaType,
            RuleCode = ruleCode,
            Severity = severity,
            Status = status,
            PageUrl = pageUrl,
            Format = format,
            ParsingStatus = parsingStatus,
            ValidationStatus = validationStatus,
            SortBy = sortBy,
            SortDirection = sortDirection
        }, ct).ConfigureAwait(false);
        return new CsvStreamResult(export.FileName, export.WriteAsync);
    }
}
