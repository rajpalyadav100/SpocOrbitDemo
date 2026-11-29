using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.RunSitemapValidation;
using SpocOrbit.Platform.Application.Commands.UpdateSitemapIssueStatus;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Queries.ExportSitemaps;
using SpocOrbit.Platform.Application.Queries.GetSitemap;
using SpocOrbit.Platform.Application.Queries.GetSitemapSource;
using SpocOrbit.Platform.Application.Queries.GetSitemapComparison;
using SpocOrbit.Platform.Application.Queries.GetSitemapIssue;
using SpocOrbit.Platform.Application.Queries.GetSitemapSummary;
using SpocOrbit.Platform.Application.Queries.ListSitemapIssues;
using SpocOrbit.Platform.Application.Queries.ListSitemaps;
using SpocOrbit.Platform.Application.Queries.ListSitemapUrls;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Sitemap discovery, parsing and indexability validation (BE-ON-008), nested under the website and audit like the other On-Page endpoints. An "audit" is a crawl
/// job (<c>crawlJobId</c>). Tenant-scoped: the website and audit must belong to the caller's organization (404 otherwise). The validate endpoint queues work for
/// the background worker; every read returns that audit's own results. When the audit has no crawl data the comparison is reported as Unavailable, not as zero matches.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/audits/{crawlJobId:guid}/sitemaps")]
[Authorize]
public sealed class SitemapsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Queues (or re-queues) the sitemap validation of a completed audit. 202 with the run; a run already queued or running is returned unchanged
    /// (<c>alreadyInProgress</c>). 409 if the audit is not completed.</summary>
    [HttpPost("validate")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Validate(Guid websiteId, Guid crawlJobId, CancellationToken ct) =>
        Accepted(await Mediator.Send(new RunSitemapValidationRequest { WebsiteId = websiteId, CrawlJobId = crawlJobId }, ct).ConfigureAwait(false));

    /// <summary>Dashboard totals: sitemap, index and file counts, URL counts by status, crawl matches, processing status and last processed time.</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(Guid websiteId, Guid crawlJobId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetSitemapSummaryRequest { WebsiteId = websiteId, CrawlJobId = crawlJobId }, ct).ConfigureAwait(false));

    /// <summary>Sitemap versus crawl comparison (matched, sitemap-only, crawl-only, canonical conflicts, noindex). State "Unavailable" when there is no crawl data.</summary>
    [HttpGet("comparison")]
    public async Task<IActionResult> Comparison(Guid websiteId, Guid crawlJobId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetSitemapComparisonRequest { WebsiteId = websiteId, CrawlJobId = crawlJobId }, ct).ConfigureAwait(false));

    /// <summary>Discovered sitemap files with search, type, validation-status and discovery-source filters, sorting and paging.</summary>
    [HttpGet("")]
    public async Task<IActionResult> List(
        Guid websiteId,
        Guid crawlJobId,
        [FromQuery] string? search,
        [FromQuery] string? type,
        [FromQuery] string? status,
        [FromQuery] string? discovery,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListSitemapsRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = crawlJobId,
            Search = search,
            Type = type,
            Status = status,
            Discovery = discovery,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Sitemap issues (one row per SM rule) with search, severity and rule filters, sorting and paging.</summary>
    [HttpGet("issues")]
    public async Task<IActionResult> Issues(
        Guid websiteId,
        Guid crawlJobId,
        [FromQuery] string? search,
        [FromQuery] string? severity,
        [FromQuery] string? ruleCode,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListSitemapIssuesRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = crawlJobId,
            Search = search,
            Severity = severity,
            RuleCode = ruleCode,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>GAP-06: streams a CSV of the filtered issues (<c>scope=issues</c>, default) or of one sitemap file's filtered URLs (<c>scope=urls</c> with
    /// <c>sitemapId</c>), with the same filters and order as the lists (no paging: the whole filtered set). 409 for issues when the audit has no completed run.</summary>
    [HttpGet("export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Export(
        Guid websiteId,
        Guid crawlJobId,
        CancellationToken ct,
        [FromQuery] string scope = SitemapExportScopes.Issues,
        [FromQuery] Guid? sitemapId = null,
        [FromQuery] string? search = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? ruleCode = null,
        [FromQuery] string? status = null,
        [FromQuery] string? indexability = null,
        [FromQuery] string? canonicalStatus = null,
        [FromQuery] bool? foundInCrawl = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var export = await Mediator.Send(new ExportSitemapsRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = crawlJobId,
            Scope = scope,
            SitemapId = sitemapId,
            Search = search,
            Severity = severity,
            RuleCode = ruleCode,
            Status = status,
            Indexability = indexability,
            CanonicalStatus = canonicalStatus,
            FoundInCrawl = foundInCrawl,
            SortBy = sortBy,
            SortDirection = sortDirection
        }, ct).ConfigureAwait(false);
        return new CsvStreamResult(export.FileName, export.WriteAsync);
    }

    /// <summary>Detail of one sitemap issue: severity, affected URLs, sitemap, XML error or comparison evidence, recommendation, audit run and detection dates.</summary>
    [HttpGet("issues/{issueId:guid}")]
    public async Task<IActionResult> Issue(Guid websiteId, Guid crawlJobId, Guid issueId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetSitemapIssueRequest { WebsiteId = websiteId, CrawlJobId = crawlJobId, IssueId = issueId }, ct).ConfigureAwait(false));

    /// <summary>Body of the status update.</summary>
    public sealed record UpdateSitemapStatusBody(string Status);

    /// <summary>GAP-24: sets the GAP-18 unified status of the issue's rule across the website (Open, InReview, Accepted, Ignored, Fixed) or IgnoredThisRun for this
    /// audit only. Resolved is never accepted (422); a rule with nothing affected is a 409.</summary>
    [HttpPatch("issues/{issueId:guid}/status")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateIssueStatus(Guid websiteId, Guid crawlJobId, Guid issueId, [FromBody] UpdateSitemapStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateSitemapIssueStatusRequest { WebsiteId = websiteId, CrawlJobId = crawlJobId, IssueId = issueId, Status = body.Status }, ct)
            .ConfigureAwait(false));

    /// <summary>Detail of one sitemap file: download evidence, counts, parent sitemap and discovery source.</summary>
    [HttpGet("{sitemapId:guid}")]
    public async Task<IActionResult> Detail(Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetSitemapRequest { WebsiteId = websiteId, CrawlJobId = crawlJobId, SitemapId = sitemapId }, ct).ConfigureAwait(false));

    /// <summary>Design gap 7: the XML of one sitemap file as downloaded during the audit (cut at the configured size), or why it is not available.</summary>
    [HttpGet("{sitemapId:guid}/source")]
    public async Task<IActionResult> Source(Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetSitemapSourceRequest { WebsiteId = websiteId, CrawlJobId = crawlJobId, SitemapId = sitemapId }, ct).ConfigureAwait(false));

    /// <summary>URLs of one sitemap with URL search, validation-status, indexability, canonical-match and found-in-crawl filters, sorting and paging.</summary>
    [HttpGet("{sitemapId:guid}/urls")]
    public async Task<IActionResult> Urls(
        Guid websiteId,
        Guid crawlJobId,
        Guid sitemapId,
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? indexability,
        [FromQuery] string? canonicalStatus,
        [FromQuery] bool? foundInCrawl,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListSitemapUrlsRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = crawlJobId,
            SitemapId = sitemapId,
            Search = search,
            Status = status,
            Indexability = indexability,
            CanonicalStatus = canonicalStatus,
            FoundInCrawl = foundInCrawl,
            SortBy = sortBy,
            SortDirection = sortDirection,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));
}
