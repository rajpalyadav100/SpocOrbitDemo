using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.GenerateSeoCopySuggestion;
using SpocOrbit.Platform.Application.Commands.UpdateSeoFindingStatus;
using SpocOrbit.Platform.Application.Queries.GetSeoOverview;
using SpocOrbit.Platform.Application.Queries.ListSeoFindings;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>SEO findings for a website (DG-SEO-001). Tenant-scoped. Findings are diagnosed automatically
/// on crawl; users act on the included fix suggestion and mark the finding Resolved or Ignored.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/seo")]
[Authorize]
public sealed class SeoController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>DG-ON-001-BE: On-Page SEO overview — severity counts, top issues, top affected pages and recent issues for current
    /// findings, plus the latest crawl. Optional <c>crawlJobId</c> selects a specific crawl of this website.</summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(SpocOrbit.Platform.Application.Models.BaseResponse.ApiResponse<SpocOrbit.Platform.Application.Models.Seo.SeoOverviewDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Overview(Guid websiteId, [FromQuery] Guid? crawlJobId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetSeoOverviewRequest
        {
            WebsiteId = websiteId,
            CrawlJobId = crawlJobId
        }, ct).ConfigureAwait(false));

    /// <summary>Lists SEO findings, optionally filtered by category, severity and status.</summary>
    [HttpGet("findings")]
    public async Task<IActionResult> Findings(
        Guid websiteId,
        [FromQuery] SeoCategory? category,
        [FromQuery] SeoSeverity? severity,
        [FromQuery] FindingStatus? status,
        CancellationToken ct) =>
        Ok(await Mediator.Send(new ListSeoFindingsRequest
        {
            WebsiteId = websiteId,
            Category = category,
            Severity = severity,
            Status = status
        }, ct).ConfigureAwait(false));

    /// <summary>GAP-18: sets the unified issue status of a finding (Open, InReview, Accepted, Ignored, Fixed); the same status shows in Issue Lifecycle.
    /// Resolved is answered with 409: it only follows a passed verification. If the crawler detects the same issue again later, it automatically re-opens.</summary>
    [HttpPatch("findings/{findingId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid websiteId,
        Guid findingId,
        [FromBody] UpdateSeoFindingStatusBody body,
        CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateSeoFindingStatusRequest
        {
            WebsiteId = websiteId,
            FindingId = findingId,
            Status = body.Status
        }, ct).ConfigureAwait(false));

    /// <summary>Re-fetches the finding's live page and asks the AI copy assistant for a page-specific
    /// title/meta description suggestion, grounded in the page's actual current content.</summary>
    [HttpPost("findings/{findingId:guid}/suggestion")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> GenerateCopySuggestion(
        Guid websiteId,
        Guid findingId,
        CancellationToken ct) =>
        Ok(await Mediator.Send(new GenerateSeoCopySuggestionRequest
        {
            WebsiteId = websiteId,
            FindingId = findingId
        }, ct).ConfigureAwait(false));
}

/// <summary>GAP-18: one of the unified issue statuses (Open, InReview, Accepted, Ignored, Fixed); Resolved is answered with 409.</summary>
public sealed record UpdateSeoFindingStatusBody(string Status);
