using Asp.Versioning;
using SpocOrbit.Platform.Application.Queries.GetComparisonDetail;
using SpocOrbit.Platform.Application.Queries.GetComparisonHistory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Baseline &amp; Regression Engine (DG-MON-001): crawl-to-crawl comparison history for a
/// website. Purely informational — never changes a finding's status; see VerificationService for
/// the only code path that can mark a finding Resolved.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/comparisons")]
[Authorize]
public sealed class ComparisonsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>History of crawl comparisons for this website, most recent first — the first entry
    /// is also "the latest comparison" for trend cards.</summary>
    [HttpGet]
    public async Task<IActionResult> History(Guid websiteId, [FromQuery] int limit, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetComparisonHistoryRequest { WebsiteId = websiteId, Limit = limit <= 0 ? 20 : limit }, ct)
            .ConfigureAwait(false));

    /// <summary>Item-level detail for one comparison, optionally filtered to a single classification
    /// (New/Resolved/Unchanged/Regressed/Baseline).</summary>
    [HttpGet("{comparisonId:guid}")]
    public async Task<IActionResult> Detail(Guid websiteId, Guid comparisonId, [FromQuery] string? classification, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetComparisonDetailRequest { WebsiteId = websiteId, ComparisonId = comparisonId, Classification = classification }, ct)
            .ConfigureAwait(false));
}
