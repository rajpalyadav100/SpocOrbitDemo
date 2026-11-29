using Asp.Versioning;
using SpocOrbit.Platform.Application.Queries.GetWeeklyReportDetail;
using SpocOrbit.Platform.Application.Queries.GetWeeklyReports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Weekly reports (DG-MON-002). Reports are generated automatically after each crawl
/// comparison (see ReportingService) — this controller is read-only.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    [HttpGet("websites/{websiteId:guid}/reports")]
    public async Task<IActionResult> List(Guid websiteId, [FromQuery] int limit, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetWeeklyReportsRequest { WebsiteId = websiteId, Limit = limit <= 0 ? 20 : limit }, ct)
            .ConfigureAwait(false));

    /// <summary>Report content plus per-recipient delivery status — the "email preview/status" task.</summary>
    [HttpGet("reports/{reportId:guid}")]
    public async Task<IActionResult> Detail(Guid reportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetWeeklyReportDetailRequest { ReportId = reportId }, ct).ConfigureAwait(false));
}
