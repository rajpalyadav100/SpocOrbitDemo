using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.RunOnPageCrawlNow;
using SpocOrbit.Platform.Application.Commands.SaveOnPageSettings;
using SpocOrbit.Platform.Application.Queries.GetOnPageSettings;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// DG-ON-017: On-Page SEO Settings for a website (website-scoped per the repo convention: the story's <c>/on-page-seo/settings</c>
/// maps to <c>websites/{websiteId}/crawl-settings</c>). Configures the existing crawl scheduler, the auto-run module selection, crawl
/// scope, execution behaviour and the caller's crawl notifications. Writes need OrgMember; the tenant always comes from the JWT.
/// <para>
/// Module codes: TechnicalSeo, Metadata, ContentQuality, LinksImages, Sitemaps, StructuredData, PagePerformance, Recommendations
/// (KeywordMapping and AuditMonitoring are listed but not selectable). Defaults: Weekly, Monday 02:00 UTC, disabled; every module
/// except PagePerformance. Schedules are Daily (plan feature <c>crawl_frequency_daily</c>), Weekly or Monthly (GAP-30: <c>dayOfMonth</c>
/// 1-28), computed in the chosen timezone
/// (DST aware). robots.txt, overlap prevention and the plan's pages-per-website limit are always enforced.
/// </para>
/// <para>
/// DG-ON-018 (additive): <c>notifications</c> also carries <c>crawlPartial</c>, <c>reportOnScheduledCompletion</c> and
/// <c>reportOnManualCompletion</c> (the caller's own crawl completion email report opt-in, off by default). Omitted fields keep their value.
/// </para>
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/crawl-settings")]
[Authorize]
public sealed class CrawlSettingsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Saved settings (or product defaults), module registry with availability, plan page limit and next scheduled run.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageSettingsRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>
    /// Saves the settings atomically and returns the normalized result with the recalculated next run. 422 for invalid values
    /// (unknown module, page limit above the plan, robots.txt off, bad timezone); 402 for plan-gated choices (Daily, Page Performance).
    /// </summary>
    [HttpPut]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Save(Guid websiteId, [FromBody] SaveOnPageSettingsRequest request, CancellationToken ct)
    {
        request.WebsiteId = websiteId;
        return Ok(await Mediator.Send(request, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// Queues a crawl with the saved settings through the existing crawl job worker (202). When a crawl is already running for the
    /// website, that job is returned with <c>alreadyRunning = true</c> instead of starting another.
    /// </summary>
    [HttpPost("run-now")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> RunNow(Guid websiteId, CancellationToken ct)
    {
        var response = await Mediator.Send(new RunOnPageCrawlNowRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false);
        var location = $"/api/v1/websites/{websiteId}/crawl/jobs/{response.Payload!.JobId}";
        return Accepted(location, response);
    }
}
