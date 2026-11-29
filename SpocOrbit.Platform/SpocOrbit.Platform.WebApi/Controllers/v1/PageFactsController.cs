using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.StartPageFactsExtraction;
using SpocOrbit.Platform.Application.Queries.GetExtractionSummary;
using SpocOrbit.Platform.Application.Queries.GetPageFacts;
using SpocOrbit.Platform.Application.Queries.GetPageFactsOverview;
using SpocOrbit.Platform.Application.Queries.ListPageFactElements;
using SpocOrbit.Platform.Application.Queries.ListPageFacts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// HTML extraction and normalized page facts (DG-ON-003). An "audit" is a crawl job (<c>auditId</c> = crawl job id). Tenant-scoped:
/// the website and audit must belong to the caller's organization (404 otherwise). Raw HTML and sensitive headers are never returned.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/audits/{auditId:guid}")]
[Authorize]
public sealed class PageFactsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>API 1: queues extraction for the eligible pages of a completed audit. 409 if already queued or the audit is not completed.</summary>
    [HttpPost("extractions")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Start(Guid websiteId, Guid auditId, [FromBody] StartExtractionBody? body, CancellationToken ct) =>
        Accepted(await Mediator.Send(new StartPageFactsExtractionRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            RetryFailedOnly = body?.RetryFailedOnly ?? false
        }, ct).ConfigureAwait(false));

    /// <summary>API 2: extraction summary calculated from persisted results.</summary>
    [HttpGet("extractions/summary")]
    public async Task<IActionResult> Summary(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetExtractionSummaryRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>API 3: how many extracted pages carry each element (titles, descriptions, canonicals, ...).</summary>
    [HttpGet("page-facts/overview")]
    public async Task<IActionResult> Overview(Guid websiteId, Guid auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPageFactsOverviewRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>API 4: paged extracted pages with server-side search, status/type/issues filters and sorting.</summary>
    [HttpGet("page-facts")]
    public async Task<IActionResult> List(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? type,
        [FromQuery] string? issues,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListPageFactsRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Search = search,
            Status = status,
            Type = type,
            Issues = issues,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>API 6: paged extracted elements (headings, images, links, structuredData, response) with source page references.</summary>
    [HttpGet("page-facts/elements")]
    public async Task<IActionResult> Elements(
        Guid websiteId,
        Guid auditId,
        [FromQuery] string? type,
        [FromQuery] string? search,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25) =>
        Ok(await Mediator.Send(new ListPageFactElementsRequest
        {
            WebsiteId = websiteId,
            AuditId = auditId,
            Type = type ?? string.Empty,
            Search = search,
            Page = pageNumber,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>API 5: complete normalized facts of one crawled page of the audit.</summary>
    [HttpGet("page-facts/{crawlPageId:guid}")]
    public async Task<IActionResult> Detail(Guid websiteId, Guid auditId, Guid crawlPageId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPageFactsRequest { WebsiteId = websiteId, AuditId = auditId, CrawlPageId = crawlPageId }, ct)
            .ConfigureAwait(false));
}

/// <summary>Body of API 1; optional (defaults to extracting every eligible page).</summary>
public sealed record StartExtractionBody(bool RetryFailedOnly = false);
