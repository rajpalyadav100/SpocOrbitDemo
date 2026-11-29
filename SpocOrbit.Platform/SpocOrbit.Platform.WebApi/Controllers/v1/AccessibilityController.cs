using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.UpdateA11yFindingStatus;
using SpocOrbit.Platform.Application.Queries.GetA11yFinding;
using SpocOrbit.Platform.Application.Queries.GetA11ySummary;
using SpocOrbit.Platform.Application.Queries.ListA11yFindings;
using SpocOrbit.Platform.Application.Queries.ListA11yPages;
using SpocOrbit.Platform.Application.Queries.ListA11yRules;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Automated accessibility findings for a website (DG-A11Y-001), detected via axe-core during
/// crawl. Tenant-scoped. IMPORTANT: these are automated scan results, not a legal accessibility
/// certification or audit — see acceptance criteria in DG-A11Y-001. Results flagged
/// <c>needsManualReview</c> are cases axe-core could not determine automatically and require a human
/// to confirm; they are never surfaced as a confirmed failure.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/accessibility")]
[Authorize]
public sealed class AccessibilityController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Counts of automated issues and items needing review for the latest completed crawl (or
    /// <c>crawlJobId</c>). Always includes the disclaimer; there is no pass/fail flag or score.</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(Guid websiteId, [FromQuery] Guid? crawlJobId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetA11ySummaryRequest { WebsiteId = websiteId, CrawlJobId = crawlJobId }, ct).ConfigureAwait(false));

    /// <summary>Lists accessibility findings, filtered by severity, status, review type, rule, URL, WCAG level
    /// and principle; paged and sortable. Defaults to the latest completed crawl.</summary>
    [HttpGet("findings")]
    public async Task<IActionResult> Findings(
        Guid websiteId,
        [FromQuery] A11ySeverity? severity,
        [FromQuery] FindingStatus? status,
        [FromQuery] bool? needsManualReview,
        [FromQuery] Guid? crawlJobId,
        [FromQuery] string? reviewType,
        [FromQuery] string? ruleCode,
        [FromQuery] string? url,
        [FromQuery] string? wcagLevel,
        [FromQuery] string? principle,
        [FromQuery] string? sort,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25) =>
        Ok(await Mediator.Send(new ListA11yFindingsRequest
        {
            WebsiteId = websiteId,
            Severity = severity,
            Status = status,
            NeedsManualReview = needsManualReview,
            CrawlJobId = crawlJobId,
            ReviewType = reviewType,
            RuleCode = ruleCode,
            Url = url,
            WcagLevel = wcagLevel,
            Principle = principle,
            Sort = sort,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>One finding with its affected elements (selector, HTML snippet as text), rule and WCAG references.</summary>
    [HttpGet("findings/{findingId:guid}")]
    public async Task<IActionResult> Finding(Guid websiteId, Guid findingId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetA11yFindingRequest { WebsiteId = websiteId, FindingId = findingId }, ct).ConfigureAwait(false));

    /// <summary>Per-page scan status, duration, counts and error code for a crawl job.</summary>
    [HttpGet("pages")]
    public async Task<IActionResult> Pages(
        Guid websiteId,
        [FromQuery] Guid? crawlJobId,
        [FromQuery] string? status,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25) =>
        Ok(await Mediator.Send(new ListA11yPagesRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = crawlJobId,
            Status = status,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>The global rule catalogue (axe rule → platform rule, WCAG references). Not tenant data.</summary>
    [HttpGet("~/api/v{version:apiVersion}/accessibility/rules")]
    public async Task<IActionResult> Rules([FromQuery] bool includeDisabled, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListA11yRulesRequest { IncludeDisabled = includeDisabled }, ct).ConfigureAwait(false));

    /// <summary>Marks a finding Resolved (fix applied) or Ignored (won't-fix / false positive).
    /// Re-opens automatically if the crawler detects the same issue again on a later scan.</summary>
    [HttpPatch("findings/{findingId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid websiteId,
        Guid findingId,
        [FromBody] UpdateA11yFindingStatusBody body,
        CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateA11yFindingStatusRequest
        {
            WebsiteId = websiteId,
            FindingId = findingId,
            Status = body.Status
        }, ct).ConfigureAwait(false));
}

public sealed record UpdateA11yFindingStatusBody(FindingStatus Status);
