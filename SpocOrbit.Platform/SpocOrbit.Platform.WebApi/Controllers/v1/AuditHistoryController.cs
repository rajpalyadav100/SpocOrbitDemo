using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.RateLimiting;
using SpocOrbit.Platform.Application.Commands.CompareAuditSnapshots;
using SpocOrbit.Platform.Application.Queries.ExportAuditHistory;
using SpocOrbit.Platform.Application.Queries.ExportAuditSnapshot;
using SpocOrbit.Platform.Application.Queries.GetAuditComparison;
using SpocOrbit.Platform.Application.Queries.GetAuditMonitoringOverview;
using SpocOrbit.Platform.Application.Queries.GetAuditSnapshot;
using SpocOrbit.Platform.Application.Queries.ListAuditComparisons;
using SpocOrbit.Platform.Application.Queries.ListAuditHistory;
using SpocOrbit.Platform.Application.Queries.ListAuditSnapshotIssues;
using SpocOrbit.Platform.Application.Queries.ListAuditSnapshotPages;
using SpocOrbit.Platform.Application.Queries.ListAuditSnapshotRecommendations;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Body of the compare-snapshots call.</summary>
public sealed record CompareAuditSnapshotsBody(Guid FromSnapshotId, Guid ToSnapshotId);

/// <summary>
/// DG-ON-013 Flow 1: audit monitoring overview, immutable audit snapshot history and snapshot comparison. The story's
/// <c>/on-page-seo/audit-history</c> paths follow the repo's website-scoped convention (<c>websites/{websiteId}/...</c>, see DG-ON-012-NOTES).
/// The tenant always comes from the JWT; another tenant's snapshot or comparison is reported as 404.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}")]
[Authorize]
public sealed class AuditHistoryController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Audit monitoring dashboard aggregates for [from, to) (UTC, default last 30 days) with the previous period.</summary>
    [HttpGet("audit-monitoring/overview")]
    public async Task<IActionResult> Overview(Guid websiteId, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAuditMonitoringOverviewRequest { WebsiteId = websiteId, From = from, To = to }, ct).ConfigureAwait(false));

    /// <summary>Paged, sortable, filterable audit snapshot list.</summary>
    [HttpGet("audit-history")]
    public async Task<IActionResult> List(Guid websiteId, [FromQuery] int page, [FromQuery] int pageSize, [FromQuery] string? search,
        [FromQuery] string? status, [FromQuery] string? type, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditHistoryRequest
        {
            WebsiteId = websiteId, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 10 : pageSize, Search = search,
            Status = status, Type = type, From = from, To = to, SortBy = sortBy, SortDirection = sortDirection
        }, ct).ConfigureAwait(false));

    /// <summary>Design gap 6: the audit history list as CSV, with the list's filters and sort.</summary>
    [HttpGet("audit-history/export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Export(Guid websiteId, [FromQuery] string? search, [FromQuery] string? status, [FromQuery] string? type,
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct)
    {
        var export = await Mediator.Send(new ExportAuditHistoryRequest
        {
            WebsiteId = websiteId, Search = search, Status = status, Type = type, From = from, To = to, SortBy = sortBy, SortDirection = sortDirection
        }, ct).ConfigureAwait(false);
        return new CsvStreamResult(export.FileName, export.WriteAsync);
    }

    /// <summary>Design gap 6: download of one snapshot (its stored issues as CSV).</summary>
    [HttpGet("audit-history/{snapshotId:guid}/export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> ExportSnapshot(Guid websiteId, Guid snapshotId, CancellationToken ct)
    {
        var export = await Mediator.Send(new ExportAuditSnapshotRequest { WebsiteId = websiteId, SnapshotId = snapshotId }, ct).ConfigureAwait(false);
        return new CsvStreamResult(export.FileName, export.WriteAsync);
    }

    /// <summary>Stored snapshot detail (summary, scores, categories, execution details, lifecycle activity).</summary>
    [HttpGet("audit-history/{snapshotId:guid}")]
    public async Task<IActionResult> Detail(Guid websiteId, Guid snapshotId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAuditSnapshotRequest { WebsiteId = websiteId, SnapshotId = snapshotId }, ct).ConfigureAwait(false));

    /// <summary>Issues stored in the snapshot.</summary>
    [HttpGet("audit-history/{snapshotId:guid}/issues")]
    public async Task<IActionResult> Issues(Guid websiteId, Guid snapshotId, [FromQuery] int page, [FromQuery] int pageSize,
        [FromQuery] string? severity, [FromQuery] string? category, [FromQuery] string? search, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditSnapshotIssuesRequest
        {
            WebsiteId = websiteId, SnapshotId = snapshotId, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize,
            Severity = severity, Category = category, Search = search
        }, ct).ConfigureAwait(false));

    /// <summary>Pages crawled by the audit behind the snapshot.</summary>
    [HttpGet("audit-history/{snapshotId:guid}/pages")]
    public async Task<IActionResult> Pages(Guid websiteId, Guid snapshotId, [FromQuery] int page, [FromQuery] int pageSize,
        [FromQuery] string? search, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditSnapshotPagesRequest
        {
            WebsiteId = websiteId, SnapshotId = snapshotId, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize, Search = search
        }, ct).ConfigureAwait(false));

    /// <summary>Fix recommendations associated with the snapshot's issues.</summary>
    [HttpGet("audit-history/{snapshotId:guid}/recommendations")]
    public async Task<IActionResult> Recommendations(Guid websiteId, Guid snapshotId, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditSnapshotRecommendationsRequest
        {
            WebsiteId = websiteId, SnapshotId = snapshotId, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Compares two snapshots of this website (the pair is stored once).</summary>
    [HttpPost("audit-history/compare")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Compare(Guid websiteId, [FromBody] CompareAuditSnapshotsBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new CompareAuditSnapshotsRequest
        {
            WebsiteId = websiteId, FromSnapshotId = body.FromSnapshotId, ToSnapshotId = body.ToSnapshotId
        }, ct).ConfigureAwait(false));

    /// <summary>Stored snapshot comparisons of this website, most recent first.</summary>
    [HttpGet("audit-history/comparisons")]
    public async Task<IActionResult> Comparisons(Guid websiteId, [FromQuery] int page, [FromQuery] int pageSize, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListAuditComparisonsRequest
        {
            WebsiteId = websiteId, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 10 : pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>One stored comparison, optionally filtered to a classification.</summary>
    [HttpGet("audit-history/comparisons/{comparisonId:guid}")]
    public async Task<IActionResult> ComparisonDetail(Guid websiteId, Guid comparisonId, [FromQuery] string? classification, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAuditComparisonRequest { WebsiteId = websiteId, ComparisonId = comparisonId, Classification = classification }, ct)
            .ConfigureAwait(false));
}
