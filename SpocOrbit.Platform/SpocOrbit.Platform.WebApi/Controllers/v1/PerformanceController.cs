using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.AnalyzePerformancePage;
using SpocOrbit.Platform.Application.Commands.ExplainPerformanceRecommendation;
using SpocOrbit.Platform.Application.Commands.GeneratePerformanceRecommendations;
using SpocOrbit.Platform.Application.Commands.StartPerformanceAudit;
using SpocOrbit.Platform.Application.Queries.GetPerformanceAudit;
using SpocOrbit.Platform.Application.Queries.GetPerformanceCoreWebVitals;
using SpocOrbit.Platform.Application.Queries.GetPerformanceOverview;
using SpocOrbit.Platform.Application.Queries.GetPerformancePage;
using SpocOrbit.Platform.Application.Queries.GetPerformanceRecommendation;
using SpocOrbit.Platform.Application.Queries.ListPerformanceAudits;
using SpocOrbit.Platform.Application.Queries.ListPerformancePageIssues;
using SpocOrbit.Platform.Application.Queries.ListPerformancePageMetrics;
using SpocOrbit.Platform.Application.Queries.ListPerformancePages;
using SpocOrbit.Platform.Application.Queries.ListPerformanceRecommendations;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Page performance and Core Web Vitals (DG-ON-012 Flow 1), nested under the website like the other On-Page endpoints (the story's <c>/on-page-seo/performance</c> routes follow the
/// existing <c>websites/{websiteId}/...</c> convention). Tenant-scoped: the website (and any page, audit or recommendation reached through it) must belong to the caller's
/// organization (404 otherwise). Audit endpoints queue work for the background worker (202). Lab and Field metrics are never merged, an unmeasured metric is returned as
/// unavailable (never 0), and AI output is always a suggestion that is never applied to the website.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/performance")]
[Authorize]
public sealed class PerformanceController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of the audit start request: every field is optional (defaults: latest completed crawl, every eligible page, Mobile and Desktop). <c>device</c> (Mobile, Desktop or Both) and <c>pageId</c> are shorthands for <c>devices</c> and <c>pageIds</c>.</summary>
    public sealed record StartPerformanceAuditBody(Guid? CrawlJobId, List<Guid>? PageIds, List<string>? Devices, string? Device, Guid? PageId);

    /// <summary>Body of the analyze-page request.</summary>
    public sealed record AnalyzePerformancePageBody(List<string>? Devices);

    /// <summary>Body of the recommendation generation request.</summary>
    public sealed record GeneratePerformanceRecommendationsBody(Guid AuditId, Guid? PageId);

    /// <summary>Queues a performance audit of the website's eligible pages (or the selected pages). 202 with the audit; an audit already queued or running is returned unchanged.
    /// 409 when the provider is not configured or there is nothing to measure; 402 when the plan limit is reached.</summary>
    [HttpPost("audits")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> StartAudit(Guid websiteId, [FromBody] StartPerformanceAuditBody? body, CancellationToken ct) =>
        Accepted(await Mediator.Send(new StartPerformanceAuditRequest { WebsiteId = websiteId, CrawlJobId = body?.CrawlJobId, PageIds = body?.PageIds, Devices = body?.Devices, Device = body?.Device, PageId = body?.PageId }, ct).ConfigureAwait(false));

    /// <summary>The website's audits, newest first (id, status Queued/Running/Completed/Partial/Failed, device, progress), for the audit run selector.</summary>
    [HttpGet("audits")]
    public async Task<IActionResult> Audits(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListPerformanceAuditsRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>Audit status and progress with the provider status of every page and device.</summary>
    [HttpGet("audits/{auditId:guid}")]
    public async Task<IActionResult> Audit(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformanceAuditRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Website overview: official scores, Core Web Vitals per Lab/Field and device, score trend, issue and recommendation counts.</summary>
    [HttpGet("overview")]
    public async Task<IActionResult> Overview(Guid websiteId, [FromQuery] Guid? auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformanceOverviewRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Core Web Vitals screen: LCP, INP and CLS cards and trends keyed by metric code, filterable by audit, page, device, Lab/Field (<c>measurementType</c>) and date range (<c>from</c>/<c>to</c>). One trend line per device, Lab/Field and provider.</summary>
    [HttpGet("core-web-vitals")]
    public async Task<IActionResult> CoreWebVitals(
        Guid websiteId,
        [FromQuery] Guid? auditId,
        [FromQuery] Guid? pageId,
        [FromQuery] string? device,
        [FromQuery] string? measurementType,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformanceCoreWebVitalsRequest { WebsiteId = websiteId, AuditId = auditId, PageId = pageId, Device = device, MeasurementType = measurementType, DateFrom = from, DateTo = to }, ct).ConfigureAwait(false));

    /// <summary>Page-wise performance list: search, device, source, Lab/Field, rating, metric and date range filters, sorting by score or measurement date, paging.</summary>
    [HttpGet("pages")]
    public async Task<IActionResult> Pages(
        Guid websiteId,
        [FromQuery] Guid? auditId,
        [FromQuery] string? search,
        [FromQuery] string? device,
        [FromQuery] string? source,
        [FromQuery] string? measurementType,
        [FromQuery] string? rating,
        [FromQuery] string? metric,
        [FromQuery] DateTimeOffset? dateFrom,
        [FromQuery] DateTimeOffset? dateTo,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListPerformancePagesRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            Device = device,
            Source = source,
            MeasurementType = measurementType,
            Rating = rating,
            Metric = metric,
            DateFrom = dateFrom,
            DateTo = dateTo,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>One page's performance: every metric of Mobile and Desktop, Lab and Field, with explicit unavailable states.</summary>
    [HttpGet("pages/{pageId:guid}")]
    public async Task<IActionResult> Page(Guid websiteId, Guid pageId, [FromQuery] Guid? auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformancePageRequest { WebsiteId = websiteId, PageId = pageId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Metric history of one page (newest first) with device, Lab/Field, metric and date filters.</summary>
    [HttpGet("pages/{pageId:guid}/metrics")]
    public async Task<IActionResult> PageMetrics(
        Guid websiteId,
        Guid pageId,
        [FromQuery] Guid? auditId,
        [FromQuery] string? device,
        [FromQuery] string? measurementType,
        [FromQuery] string? metric,
        [FromQuery] DateTimeOffset? dateFrom,
        [FromQuery] DateTimeOffset? dateTo,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListPerformancePageMetricsRequest
        {
            WebsiteId = websiteId,
            PageId = pageId,
            AuditId = auditId,
            Device = device,
            MeasurementType = measurementType,
            Metric = metric,
            DateFrom = dateFrom,
            DateTo = dateTo,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Performance issues of one page (Detected vs estimated Opportunity) with related metric, severity, evidence and source.</summary>
    [HttpGet("pages/{pageId:guid}/issues")]
    public async Task<IActionResult> PageIssues(Guid websiteId, Guid pageId, [FromQuery] Guid? auditId, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListPerformancePageIssuesRequest { WebsiteId = websiteId, PageId = pageId, AuditId = auditId, Page = pageNumber, PageSize = pageSize }, ct).ConfigureAwait(false));

    /// <summary>Queues a performance audit of this page only. 202 with the audit.</summary>
    [HttpPost("pages/{pageId:guid}/analyze")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> AnalyzePage(Guid websiteId, Guid pageId, [FromBody] AnalyzePerformancePageBody? body, CancellationToken ct) =>
        Accepted(await Mediator.Send(new AnalyzePerformancePageRequest { WebsiteId = websiteId, PageId = pageId, Devices = body?.Devices }, ct).ConfigureAwait(false));

    /// <summary>Improvement recommendations with category, priority, status, metric, source and page filters.</summary>
    [HttpGet("recommendations")]
    public async Task<IActionResult> Recommendations(
        Guid websiteId,
        [FromQuery] Guid? auditId,
        [FromQuery] Guid? pageId,
        [FromQuery] string? category,
        [FromQuery] string? priority,
        [FromQuery] string? status,
        [FromQuery] string? metric,
        [FromQuery] string? source,
        [FromQuery] string? search,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListPerformanceRecommendationsRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            PageId = pageId,
            Category = category,
            Priority = priority,
            Status = status,
            Metric = metric,
            Source = source,
            Search = search,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>One recommendation with its provider estimate and stored AI explanation (if any).</summary>
    [HttpGet("recommendations/{id:guid}")]
    public async Task<IActionResult> Recommendation(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformanceRecommendationRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>Creates rule-based recommendations from a finished audit's issues (optionally one page). Idempotent per audit, page and rule.</summary>
    [HttpPost("recommendations/generate")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> GenerateRecommendations(Guid websiteId, [FromBody] GeneratePerformanceRecommendationsBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new GeneratePerformanceRecommendationsRequest { WebsiteId = websiteId, AuditId = body.AuditId, PageId = body.PageId }, ct).ConfigureAwait(false));

    /// <summary>AI explanation and implementation guidance for a recommendation. A suggestion only: nothing is applied to the website. Uses the monthly AI credits; a stored explanation is returned without a new charge.</summary>
    [HttpPost("recommendations/{id:guid}/explain")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Explain(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new ExplainPerformanceRecommendationRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));
}
