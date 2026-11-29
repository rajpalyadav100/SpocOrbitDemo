using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SpocOrbit.Platform.Application.Commands.CancelOnPageReport;
using SpocOrbit.Platform.Application.Commands.CreateOnPageReport;
using SpocOrbit.Platform.Application.Commands.RequestOnPageExport;
using SpocOrbit.Platform.Application.Commands.ShareOnPageReport;
using SpocOrbit.Platform.Application.Queries.DownloadOnPageReportFile;
using SpocOrbit.Platform.WebApi.Results;
using SpocOrbit.Platform.Application.Commands.ValidateOnPageReport;
using SpocOrbit.Platform.Application.Queries.GetOnPageReport;
using SpocOrbit.Platform.Application.Queries.GetOnPageReportConfiguration;
using SpocOrbit.Platform.Application.Queries.GetOnPageReportOverview;
using SpocOrbit.Platform.Application.Queries.GetOnPageReportPreview;
using SpocOrbit.Platform.Application.Queries.GetOnPageReportSection;
using SpocOrbit.Platform.Application.Queries.GetOnPageReportStatus;
using SpocOrbit.Platform.Application.Queries.GetOnPageReportTypes;
using SpocOrbit.Platform.Application.Queries.ListOnPageReports;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Body of the validate / create report calls. The organization is never part of it (it comes from the token).</summary>
public sealed record OnPageReportBody(
    Guid WebsiteId, Guid AuditRunId, string? Name, string? ReportType, List<string>? Sections, string? Format,
    DateTimeOffset? DateFrom, DateTimeOffset? DateTo, string? PageScope, string? Severity, string? Category);

/// <summary>Body of the share request: teammates' emails (members of the organization only) and an optional note.</summary>
public sealed record OnPageShareBody(List<string>? Recipients, string? Message);

/// <summary>Body of the export request. The organization is never part of it (it comes from the token).</summary>
public sealed record OnPageExportBody(string? Format, string? Dataset, List<string>? Sections);

/// <summary>
/// DG-ON-014 Flow 1: On-Page SEO report types, configuration, validation, creation, status, preview, section data and history. The routes follow
/// the story (<c>/on-page-seo/reports</c>); website and audit run are request parameters. The tenant always comes from the JWT; another tenant's
/// website, audit or report is reported as 404. The existing weekly-report routes (<c>ReportsController</c>) are untouched.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/on-page-seo/reports")]
[Authorize]
public sealed class OnPageReportsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Available report types with the sections and formats each supports.</summary>
    [HttpGet("types")]
    public async Task<IActionResult> Types(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageReportTypesRequest(), ct).ConfigureAwait(false));

    /// <summary>Supported report sections, formats, severities and limits.</summary>
    [HttpGet("configuration")]
    public async Task<IActionResult> Configuration(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageReportConfigurationRequest(), ct).ConfigureAwait(false));

    /// <summary>Validates a report configuration without creating a report.</summary>
    [HttpPost("validate")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Validate([FromBody] OnPageReportBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new ValidateOnPageReportRequest
        {
            WebsiteId = body.WebsiteId, AuditRunId = body.AuditRunId, Name = body.Name ?? string.Empty, ReportType = body.ReportType ?? string.Empty,
            Sections = body.Sections, Format = body.Format ?? string.Empty, DateFrom = body.DateFrom, DateTo = body.DateTo,
            PageScope = body.PageScope, Severity = body.Severity, Category = body.Category
        }, ct).ConfigureAwait(false));

    /// <summary>Queues a report for generation. Honours the Idempotency-Key header: a repeat returns the existing report.</summary>
    [HttpPost]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Create([FromBody] OnPageReportBody body, CancellationToken ct)
    {
        var response = await Mediator.Send(new CreateOnPageReportRequest
        {
            WebsiteId = body.WebsiteId, AuditRunId = body.AuditRunId, Name = body.Name ?? string.Empty, ReportType = body.ReportType ?? string.Empty,
            Sections = body.Sections, Format = body.Format ?? string.Empty, DateFrom = body.DateFrom, DateTo = body.DateTo,
            PageScope = body.PageScope, Severity = body.Severity, Category = body.Category,
            IdempotencyKey = Request.Headers.TryGetValue("Idempotency-Key", out var key) ? key.ToString() : null
        }, ct).ConfigureAwait(false);
        return Accepted($"{Request.Path.Value!.TrimEnd('/')}/{response.Payload!.Id}", response);
    }

    /// <summary>DG-ON-014 F2.3: queues a PDF (executive summary) or CSV (one dataset) export of the report. Honours the Idempotency-Key header; an identical active export is returned instead.</summary>
    [HttpPost("{reportId:guid}/exports")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> RequestExport(Guid reportId, [FromBody] OnPageExportBody body, CancellationToken ct)
    {
        var response = await Mediator.Send(new RequestOnPageExportRequest
        {
            ReportId = reportId, Format = body.Format ?? string.Empty, Dataset = body.Dataset, Sections = body.Sections,
            IdempotencyKey = Request.Headers.TryGetValue("Idempotency-Key", out var key) ? key.ToString() : null
        }, ct).ConfigureAwait(false);
        return Accepted($"{Request.PathBase}/api/v1/on-page-seo/exports/{response.Payload!.Id}", response);
    }

    /// <summary>DG-ON-014 F2.7: authorized download of the file generated with the report itself (same checks as an export download).</summary>
    [HttpGet("{reportId:guid}/download")]
    public async Task<IActionResult> DownloadReportFile(Guid reportId, CancellationToken ct)
    {
        var response = await Mediator.Send(new DownloadOnPageReportFileRequest { ReportId = reportId }, ct).ConfigureAwait(false);
        return new FileBytesResult(response.Payload!);
    }

    /// <summary>Report Center cards: reports by state and export downloads for the optional website and period.</summary>
    [HttpGet("overview")]
    public async Task<IActionResult> Overview([FromQuery] Guid? websiteId, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageReportOverviewRequest { WebsiteId = websiteId, From = from, To = to }, ct).ConfigureAwait(false));

    /// <summary>Emails a link to a completed report to teammates (members of the caller's organization only; there is no public link).</summary>
    [HttpPost("{reportId:guid}/share")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Share(Guid reportId, [FromBody] OnPageShareBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new ShareOnPageReportRequest { ReportId = reportId, Recipients = body.Recipients ?? new List<string>(), Message = body.Message }, ct).ConfigureAwait(false));

    /// <summary>Cancels a queued or running report (idempotent). A finished report cannot be cancelled.</summary>
    [HttpPost("{reportId:guid}/cancel")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> Cancel(Guid reportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new CancelOnPageReportRequest { ReportId = reportId }, ct).ConfigureAwait(false));

    /// <summary>Paged, searchable, filterable, sortable report history.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page, [FromQuery] int pageSize, [FromQuery] Guid? websiteId, [FromQuery] string? search,
        [FromQuery] string? status, [FromQuery] string? reportType, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        [FromQuery] string? sortBy, [FromQuery] string? sortDirection, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListOnPageReportsRequest
        {
            Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 10 : pageSize, WebsiteId = websiteId, Search = search, Status = status,
            ReportType = reportType, From = from, To = to, SortBy = sortBy, SortDirection = sortDirection
        }, ct).ConfigureAwait(false));

    /// <summary>Report details.</summary>
    [HttpGet("{reportId:guid}")]
    public async Task<IActionResult> Detail(Guid reportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageReportRequest { ReportId = reportId }, ct).ConfigureAwait(false));

    /// <summary>Generation status, progress and transition history.</summary>
    [HttpGet("{reportId:guid}/status")]
    public async Task<IActionResult> Status(Guid reportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageReportStatusRequest { ReportId = reportId }, ct).ConfigureAwait(false));

    /// <summary>Report data for the selected sections, built from the pinned audit.</summary>
    [HttpGet("{reportId:guid}/preview")]
    public async Task<IActionResult> Preview(Guid reportId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageReportPreviewRequest { ReportId = reportId }, ct).ConfigureAwait(false));

    /// <summary>One section of the report (summary, technicalIssues, metadata, content, links, sitemap, performance).</summary>
    [HttpGet("{reportId:guid}/sections/{sectionKey}")]
    public async Task<IActionResult> Section(Guid reportId, string sectionKey, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetOnPageReportSectionRequest { ReportId = reportId, SectionKey = sectionKey }, ct).ConfigureAwait(false));
}
