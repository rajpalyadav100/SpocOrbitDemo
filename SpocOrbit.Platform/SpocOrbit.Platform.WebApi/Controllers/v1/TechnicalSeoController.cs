using System.Text.Json;
using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.EvaluateTechnicalAudit;
using SpocOrbit.Platform.Application.Commands.UpdateTechnicalFindingStatus;
using SpocOrbit.Platform.Application.Commands.UpdateTechnicalRule;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Queries.ExportTechnicalSeo;
using SpocOrbit.Platform.Application.Queries.GetTechnicalRule;
using SpocOrbit.Platform.Application.Queries.GetTechnicalSummary;
using SpocOrbit.Platform.Application.Queries.GetTechnicalTrends;
using SpocOrbit.Platform.Application.Queries.ListTechnicalFindings;
using SpocOrbit.Platform.Application.Queries.ListTechnicalPageAnalysis;
using SpocOrbit.Platform.Application.Queries.ListTechnicalRules;
using SpocOrbit.Platform.Application.Queries.ListTechnicalRuns;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Technical SEO and Indexability rule engine (DG-ON-004), nested under the website like the other On-Page endpoints; the route shape
/// matches the frontend client (<c>src/api/technicalSeoApi.ts</c>). An "audit" is a crawl job (<c>auditId</c> = crawl job id).
/// Tenant-scoped: the website and audit must belong to the caller's organization (404 otherwise). Rules are global definitions; an
/// update writes only the caller's organization override.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}")]
[Authorize]
public sealed class TechnicalSeoController : ControllerBase
{
    private const string Site = "technical-seo";
    private const string Audit = "audits/{auditId:guid}/technical-seo";

    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    // ---- rules ----

    /// <summary>Effective rules: global definition plus the organization's override.</summary>
    [HttpGet(Site + "/rules")]
    public async Task<IActionResult> Rules(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListTechnicalRulesRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    [HttpGet(Site + "/rules/{ruleCode}")]
    public async Task<IActionResult> Rule(Guid websiteId, string ruleCode, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetTechnicalRuleRequest { WebsiteId = websiteId, RuleCode = ruleCode }, ct).ConfigureAwait(false));

    /// <summary>Updates the organization's override (enabled, severity, supported settings). Owner/Admin only.</summary>
    [HttpPut(Site + "/rules/{ruleCode}")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> UpdateRule(Guid websiteId, string ruleCode, [FromBody] UpdateTechnicalRuleBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateTechnicalRuleRequest
        {
            WebsiteId = websiteId,
            RuleCode = ruleCode,
            Enabled = body.Enabled,
            Severity = body.Severity,
            Configuration = body.Configuration
        }, ct).ConfigureAwait(false));

    // ---- website level ----

    /// <summary>Summary of the website's latest evaluation.</summary>
    [HttpGet(Site + "/summary")]
    public async Task<IActionResult> WebsiteSummary(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetTechnicalSummaryRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>Recent evaluated audits, newest first.</summary>
    [HttpGet(Site + "/runs")]
    public async Task<IActionResult> Runs(Guid websiteId, CancellationToken ct, [FromQuery] int limit = 5) =>
        Ok(await Mediator.Send(new ListTechnicalRunsRequest { WebsiteId = websiteId, Limit = limit }, ct).ConfigureAwait(false));

    /// <summary>Totals of the last evaluated audits (default 6), oldest first.</summary>
    [HttpGet(Site + "/trends")]
    public async Task<IActionResult> Trends(Guid websiteId, CancellationToken ct, [FromQuery] int limit = 6) =>
        Ok(await Mediator.Send(new GetTechnicalTrendsRequest { WebsiteId = websiteId, Take = limit }, ct).ConfigureAwait(false));

    // ---- audit level ----

    /// <summary>Runs the rule engine on the stored facts of a completed audit. Empty or missing ruleCodes = every enabled rule.
    /// An explicit request re-evaluates unless the body says <c>forceReevaluation: false</c>, which returns the existing evaluation.
    /// 409 if the audit is not completed or has no extracted facts.</summary>
    [HttpPost(Audit + "/evaluations")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Evaluate(Guid websiteId, Guid auditId, [FromBody] EvaluateTechnicalBody? body, CancellationToken ct) =>
        Ok(await Mediator.Send(new EvaluateTechnicalAuditRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = auditId,
            RuleCodes = body?.RuleCodes ?? new List<string>(),
            ForceReevaluation = body?.ForceReevaluation ?? true
        }, ct).ConfigureAwait(false));

    /// <summary>Evaluation summary of one audit ("NotEvaluated" when it has none).</summary>
    [HttpGet(Audit + "/summary")]
    public async Task<IActionResult> Summary(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetTechnicalSummaryRequest { WebsiteId = websiteId, CrawlJobId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Paged rule results with severity/category/status/search filters and sorting.</summary>
    [HttpGet(Audit + "/findings")]
    public async Task<IActionResult> Findings(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? severity,
        [FromQuery] string? category,
        [FromQuery] string? status,
        [FromQuery] string? ruleCode,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListTechnicalFindingsRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = auditId,
            Search = search,
            Severity = severity,
            Category = category,
            Status = status,
            RuleCode = ruleCode,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>GAP-24: sets the GAP-18 unified status of the finding's rule across the website (Open, InReview, Accepted, Ignored, Fixed) or IgnoredThisRun for
    /// this audit only. The finding must belong to the audit's latest evaluation (404 otherwise). Resolved is never accepted (422).</summary>
    [HttpPatch(Audit + "/findings/{findingId:guid}/status")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateFindingStatus(Guid websiteId, Guid auditId, Guid findingId, [FromBody] UpdateTechnicalFindingStatusBody body,
        CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateTechnicalFindingStatusRequest { WebsiteId = websiteId, CrawlJobId = auditId, FindingId = findingId, Status = body.Status }, ct)
            .ConfigureAwait(false));

    // ---- page-level analysis tabs ----

    [HttpGet(Audit + "/indexability")]
    public Task<IActionResult> Indexability(Guid websiteId, Guid auditId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Analysis(TechnicalAnalysisKinds.Indexability, websiteId, auditId, search, status, sortBy, sortDirection, pageNumber, pageSize, ct);

    [HttpGet(Audit + "/canonicals")]
    public Task<IActionResult> Canonicals(Guid websiteId, Guid auditId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Analysis(TechnicalAnalysisKinds.Canonicals, websiteId, auditId, search, status, sortBy, sortDirection, pageNumber, pageSize, ct);

    [HttpGet(Audit + "/redirects")]
    public Task<IActionResult> Redirects(Guid websiteId, Guid auditId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Analysis(TechnicalAnalysisKinds.Redirects, websiteId, auditId, search, status, sortBy, sortDirection, pageNumber, pageSize, ct);

    [HttpGet(Audit + "/robots")]
    public Task<IActionResult> Robots(Guid websiteId, Guid auditId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Analysis(TechnicalAnalysisKinds.Robots, websiteId, auditId, search, status, sortBy, sortDirection, pageNumber, pageSize, ct);

    [HttpGet(Audit + "/response-headers")]
    public Task<IActionResult> ResponseHeaders(Guid websiteId, Guid auditId, [FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Analysis(TechnicalAnalysisKinds.ResponseHeaders, websiteId, auditId, search, status, sortBy, sortDirection, pageNumber, pageSize, ct);

    /// <summary>GAP-05: streams a CSV of the filtered findings (<c>scope=findings</c>, default) or of the indexability, canonicals or redirects
    /// tab, with the same filters and order as the lists (no paging: the whole filtered set). 409 for findings when the audit has no evaluation.</summary>
    [HttpGet(Audit + "/export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Export(
        Guid websiteId,
        Guid auditId,
        CancellationToken ct,
        [FromQuery] string scope = TechnicalExportScopes.Findings,
        [FromQuery] string? search = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? category = null,
        [FromQuery] string? status = null,
        [FromQuery] string? ruleCode = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var export = await Mediator.Send(new ExportTechnicalSeoRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = auditId,
            Scope = scope,
            Search = search,
            Severity = severity,
            Category = category,
            Status = status,
            RuleCode = ruleCode,
            SortBy = sortBy,
            SortDirection = sortDirection
        }, ct).ConfigureAwait(false);
        return new CsvStreamResult(export.FileName, export.WriteAsync);
    }

    private async Task<IActionResult> Analysis(string kind, Guid websiteId, Guid auditId, string? search, string? status, string? sortBy,
        string? sortDirection, int pageNumber, int pageSize, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListTechnicalPageAnalysisRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = auditId,
            Kind = kind,
            Search = search,
            Status = status,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));
}

/// <summary>Body of the evaluate endpoint; optional (defaults to every enabled rule, re-evaluating).</summary>
public sealed record EvaluateTechnicalBody(List<string>? RuleCodes = null, bool? ForceReevaluation = null);

/// <summary>GAP-24: body of the finding status update.</summary>
public sealed record UpdateTechnicalFindingStatusBody(string Status);

/// <summary>Body of the rule update endpoint (the UI sends <c>severity</c> and <c>enabled</c>).</summary>
public sealed record UpdateTechnicalRuleBody(bool Enabled = true, string? Severity = null, JsonElement? Configuration = null);
