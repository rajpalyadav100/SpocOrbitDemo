using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpocOrbit.Platform.Application.Commands.ArchiveOnPageExport;
using SpocOrbit.Platform.Application.Commands.CancelOnPageExport;
using SpocOrbit.Platform.Application.Commands.RetryOnPageExport;
using SpocOrbit.Platform.Application.Queries.DownloadOnPageExport;
using SpocOrbit.Platform.Application.Queries.GetOnPageExport;
using SpocOrbit.Platform.Application.Queries.GetOnPageExportStatus;
using SpocOrbit.Platform.Application.Queries.ListOnPageExports;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// DG-ON-014 Flow 2: On-Page report export jobs: list, history, details, progress, authorized download, retry, cancel and delete (archive: the file is removed, the record kept).
/// Exports are requested on the report (<c>POST on-page-seo/reports/{reportId}/exports</c>). The tenant always comes from the JWT; another tenant's export is reported as 404.
/// Downloads run every ownership, status, expiry and integrity check server-side and stream the file (no storage path or permanent URL is ever returned).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/on-page-seo/exports")]
[Authorize]
public sealed class OnPageExportsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Export jobs with status and progress (archived exports are hidden unless the status filter asks for them).</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page, [FromQuery] int pageSize, [FromQuery] Guid? reportId, [FromQuery] Guid? websiteId, [FromQuery] string? search,
        [FromQuery] string? status, [FromQuery] string? format, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct) =>
        Ok(await Mediator.Send(Build(page, pageSize, reportId, websiteId, search, status, format, from, to, sortBy, sortDirection, includeArchived: false), ct).ConfigureAwait(false));

    /// <summary>Export history: the same filters, also listing archived and expired exports.</summary>
    [HttpGet("history")]
    public async Task<IActionResult> History([FromQuery] int page, [FromQuery] int pageSize, [FromQuery] Guid? reportId, [FromQuery] Guid? websiteId, [FromQuery] string? search,
        [FromQuery] string? status, [FromQuery] string? format, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct) =>
        Ok(await Mediator.Send(Build(page, pageSize, reportId, websiteId, search, status, format, from, to, sortBy, sortDirection, includeArchived: true), ct).ConfigureAwait(false));

    /// <summary>Export details.</summary>
    [HttpGet("{exportId:guid}")]
    public async Task<IActionResult> Detail(Guid exportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageExportRequest { ExportId = exportId }, ct).ConfigureAwait(false));

    /// <summary>Export progress, timestamps and transition history.</summary>
    [HttpGet("{exportId:guid}/status")]
    public async Task<IActionResult> Status(Guid exportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageExportStatusRequest { ExportId = exportId }, ct).ConfigureAwait(false));

    /// <summary>Authorized file download (completed, not expired, owned by the caller's organization).</summary>
    [HttpGet("{exportId:guid}/download")]
    public async Task<IActionResult> Download(Guid exportId, CancellationToken ct)
    {
        var response = await Mediator.Send(new DownloadOnPageExportRequest { ExportId = exportId }, ct).ConfigureAwait(false);
        return new FileBytesResult(response.Payload!);
    }

    /// <summary>Queues a new export from a failed one.</summary>
    [HttpPost("{exportId:guid}/retry")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Retry(Guid exportId, CancellationToken ct)
    {
        var response = await Mediator.Send(new RetryOnPageExportRequest { ExportId = exportId }, ct).ConfigureAwait(false);
        return Accepted($"{Request.PathBase}/api/v1/on-page-seo/exports/{response.Payload!.Id}", response);
    }

    /// <summary>Cancels a queued or running export.</summary>
    [HttpPost("{exportId:guid}/cancel")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Cancel(Guid exportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new CancelOnPageExportRequest { ExportId = exportId }, ct).ConfigureAwait(false));

    /// <summary>Deletes an export according to policy: the file is removed and the record archived (kept for history and audit). Idempotent.</summary>
    [HttpDelete("{exportId:guid}")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Delete(Guid exportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ArchiveOnPageExportRequest { ExportId = exportId }, ct).ConfigureAwait(false));

    private static ListOnPageExportsRequest Build(int page, int pageSize, Guid? reportId, Guid? websiteId, string? search, string? status, string? format, DateTimeOffset? from,
        DateTimeOffset? to, string? sortBy, string? sortDirection, bool includeArchived) =>
        new()
        {
            Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 10 : pageSize, ReportId = reportId, WebsiteId = websiteId, Search = search, Status = status, Format = format,
            From = from, To = to, SortBy = sortBy, SortDirection = sortDirection, IncludeArchived = includeArchived
        };
}
