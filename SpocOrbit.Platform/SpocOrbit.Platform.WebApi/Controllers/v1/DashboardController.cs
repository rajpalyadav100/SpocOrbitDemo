using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Queries.GetDashboardCapabilities;
using SpocOrbit.Platform.Application.Queries.GetDashboardIssuesTrend;
using SpocOrbit.Platform.Application.Queries.GetDashboardSeoHealth;
using SpocOrbit.Platform.Application.Queries.GetDashboardSummary;
using SpocOrbit.Platform.Application.Queries.ListDashboardRecentActivity;
using SpocOrbit.Platform.Application.Queries.ListDashboardWebsites;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Main application dashboard (BE-DASH-001): read-only aggregation over existing modules. The organization comes only from the
/// token; an optional <c>websiteId</c> narrows the scope and is a 404 when it is not the caller's. <c>from</c>/<c>to</c> are inclusive
/// local dates (default: the last 30 days) and <c>timeZone</c> is an IANA/Windows id (default UTC) that also defines the ISO week
/// (Monday start) used by the weekly scan count. Unknown figures come back as <c>available: false</c> with a reason, never as 0.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/dashboard")]
[Authorize(Policy = "OrgMember")]
public sealed class DashboardController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>The four top cards: websites monitored, open problems, weekly scans and the current plan.</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] Guid? websiteId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? timeZone, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetDashboardSummaryRequest { WebsiteId = websiteId, From = from, To = to, TimeZone = timeZone }, ct)
            .ConfigureAwait(false));

    /// <summary>SEO health score (0-100) from the latest stored snapshot of each website, with a no-data state.</summary>
    [HttpGet("seo-health")]
    public async Task<IActionResult> SeoHealth([FromQuery] Guid? websiteId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? timeZone, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetDashboardSeoHealthRequest { WebsiteId = websiteId, From = from, To = to, TimeZone = timeZone }, ct)
            .ConfigureAwait(false));

    /// <summary>Daily issue counts (new, resolved, regressed, open) in the requested timezone, with the series definitions.</summary>
    [HttpGet("issues-trend")]
    public async Task<IActionResult> IssuesTrend([FromQuery] Guid? websiteId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? timeZone, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetDashboardIssuesTrendRequest { WebsiteId = websiteId, From = from, To = to, TimeZone = timeZone }, ct)
            .ConfigureAwait(false));

    /// <summary>A bounded page (<c>pageSize</c> at most 50) of website summaries.</summary>
    [HttpGet("websites")]
    public async Task<IActionResult> Websites([FromQuery] Guid? websiteId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? timeZone, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListDashboardWebsitesRequest
        {
            WebsiteId = websiteId, From = from, To = to, TimeZone = timeZone, Page = page, PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Newest-first activity from the existing audit/activity sources (<c>limit</c> at most 50).</summary>
    [HttpGet("recent-activity")]
    public async Task<IActionResult> RecentActivity([FromQuery] Guid? websiteId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? timeZone, CancellationToken ct, [FromQuery] int limit = 10) =>
        Ok(await Mediator.Send(new ListDashboardRecentActivityRequest
        {
            WebsiteId = websiteId, From = from, To = to, TimeZone = timeZone, Limit = limit
        }, ct).ConfigureAwait(false));

    /// <summary>Availability of Add Website and Run Scan with disabled reasons. Informational: each
    /// action endpoint re-checks permission and entitlement itself.</summary>
    [HttpGet("capabilities")]
    public async Task<IActionResult> Capabilities([FromQuery] Guid? websiteId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? timeZone, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetDashboardCapabilitiesRequest { WebsiteId = websiteId, From = from, To = to, TimeZone = timeZone }, ct)
            .ConfigureAwait(false));
}
