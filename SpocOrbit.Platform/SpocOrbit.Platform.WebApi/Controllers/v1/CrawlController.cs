using Asp.Versioning;
using SpocOrbit.Platform.Application.Commands.CancelCrawlJob;
using SpocOrbit.Platform.Application.Commands.CreateCrawlJob;
using SpocOrbit.Platform.Application.Commands.SaveCrawlConfiguration;
using SpocOrbit.Platform.Application.Commands.SetCrawlSchedule;
using SpocOrbit.Platform.Application.Queries.GetCrawlConfiguration;
using SpocOrbit.Platform.Application.Queries.GetCrawlJob;
using SpocOrbit.Platform.Application.Queries.GetCrawlPostRuns;
using SpocOrbit.Platform.Application.Queries.GetCrawlStatus;
using SpocOrbit.Platform.Application.Queries.ListCrawlHistory;
using SpocOrbit.Platform.Application.Queries.ListCrawlJobs;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Crawl jobs &amp; schedules for a website (DG-CRAWL-001). Tenant-scoped; job creation requires a
/// verified website and prevents duplicate active jobs (idempotent).
/// GAP-03: reads need only a signed-in user; writes (configuration, jobs, cancel, schedule) need OrgMember.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/crawl")]
[Authorize]
public sealed class CrawlController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Latest crawl state, last crawl time and next scheduled time.</summary>
    [HttpGet("status")]
    public async Task<IActionResult> Status(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCrawlStatusRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>
    /// Crawl jobs, newest first. Without query parameters this is the original un-paged list (newest 50, backward compatible);
    /// with <c>page</c> and/or <c>pageSize</c> (DG-ON-002) it returns the paged history envelope.
    /// </summary>
    [HttpGet("jobs")]
    public async Task<IActionResult> ListJobs(Guid websiteId, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct)
    {
        if (page is null && pageSize is null)
        {
            return Ok(await Mediator.Send(new ListCrawlJobsRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));
        }

        return Ok(await Mediator.Send(
            new ListCrawlHistoryRequest { WebsiteId = websiteId, Page = page ?? 1, PageSize = pageSize ?? 10 }, ct).ConfigureAwait(false));
    }

    /// <summary>DG-ON-002: one crawl job with persisted counts, progress percent and elapsed seconds (404 for another tenant's job).</summary>
    [HttpGet("jobs/{jobId:guid}")]
    public async Task<IActionResult> GetJob(Guid websiteId, Guid jobId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCrawlJobRequest { WebsiteId = websiteId, JobId = jobId }, ct).ConfigureAwait(false));

    /// <summary>
    /// GAP-08: the crawl job's automatic post-crawl analyses, one entry per module with status (Done, Processing, Skipped, Failed,
    /// Pending, NotSelected), reason and finish time (404 for another tenant's job).
    /// </summary>
    [HttpGet("jobs/{jobId:guid}/post-runs")]
    public async Task<IActionResult> GetPostRuns(Guid websiteId, Guid jobId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCrawlPostRunsRequest { WebsiteId = websiteId, JobId = jobId }, ct).ConfigureAwait(false));

    /// <summary>DG-ON-002: effective crawl configuration (saved or server defaults) with server limits, sources and policy.</summary>
    [HttpGet("configurations")]
    public async Task<IActionResult> GetConfiguration(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetCrawlConfigurationRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>DG-ON-002: creates or updates the website's crawl configuration.</summary>
    [HttpPut("configurations")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> SaveConfiguration(Guid websiteId, [FromBody] SaveCrawlConfigurationRequest request, CancellationToken ct)
    {
        request.WebsiteId = websiteId;
        request.ConfigurationId = null;
        return Ok(await Mediator.Send(request, ct).ConfigureAwait(false));
    }

    /// <summary>DG-ON-002: updates the website's existing configuration; the id must belong to this website (else 404).</summary>
    [HttpPut("configurations/{configurationId:guid}")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateConfiguration(Guid websiteId, Guid configurationId, [FromBody] SaveCrawlConfigurationRequest request, CancellationToken ct)
    {
        request.WebsiteId = websiteId;
        request.ConfigurationId = configurationId;
        return Ok(await Mediator.Send(request, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// Queues a crawl job (idempotent: returns the existing active/keyed job if present). DG-ON-002: responds 202 Accepted with a
    /// Location header for the job; the job is reported as running only once a worker has actually claimed it.
    /// </summary>
    [HttpPost("jobs")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> CreateJob(Guid websiteId, [FromBody] CreateCrawlJobRequest? request, CancellationToken ct)
    {
        request ??= new CreateCrawlJobRequest();
        request.WebsiteId = websiteId;
        // Header-based idempotency key is honoured too.
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) && Request.Headers.TryGetValue("Idempotency-Key", out var hdr))
        {
            request.IdempotencyKey = hdr.ToString();
        }
        var response = await Mediator.Send(request, ct).ConfigureAwait(false);
        var location = $"{Request.Path.Value!.TrimEnd('/')}/{response.Payload!.Id}";
        return Accepted(location, response);
    }

    /// <summary>Cancels a crawl job of the caller's organization (404 for another tenant's job).</summary>
    [HttpPost("jobs/{jobId:guid}/cancel")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> CancelJob(Guid websiteId, Guid jobId, CancellationToken ct) =>
        Ok(await Mediator.Send(new CancelCrawlJobRequest { JobId = jobId }, ct).ConfigureAwait(false));

    /// <summary>Sets the crawl schedule frequency (Manual/Daily/Weekly/Monthly) and computes the next run.</summary>
    /// <remarks>
    /// Deprecated (GAP-09): use PUT websites/{websiteId}/crawl-settings. Manual disables the schedule; Daily/Weekly enable it with the
    /// saved (or default) day, time and timezone. Daily needs the plan feature (402).
    /// </remarks>
    [HttpPut("schedule")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> SetSchedule(Guid websiteId, [FromBody] SetCrawlScheduleRequest request, CancellationToken ct)
    {
        request.WebsiteId = websiteId;
        return Ok(await Mediator.Send(request, ct).ConfigureAwait(false));
    }
}
