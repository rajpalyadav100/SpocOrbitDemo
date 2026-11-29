using Asp.Versioning;
using SpocOrbit.Platform.Application.Queries.GetProblemDashboard;
using SpocOrbit.Platform.Application.Queries.GetProblemDetail;
using SpocOrbit.Platform.Application.Queries.GetProblemFilters;
using SpocOrbit.Platform.Application.Queries.GetProblemSummary;
using SpocOrbit.Platform.Domain.Enum;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Cross-source problem dashboard (DG-PROB-001 / BE-PROB-001): a single, org-wide, paginated view over
/// every SEO and accessibility finding across all of the caller's websites. Reuses seo_findings and
/// a11y_findings directly — no separate "problems" table.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/problems")]
[Authorize]
public sealed class ProblemsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Summary counts (by dashboard status and severity) plus one filtered, sorted page of problems.
    /// The default view is "current problems" (change status other than Resolved); archived websites are left out
    /// unless named in <c>websiteIds</c>. <c>pageSize</c> ≤ 100 and the paged offset ≤ 10,000 (otherwise 422);
    /// <c>totalCount</c> stops at 10,000 and <c>totalCountCapped</c> says so. Multi-value filters are comma-separated.</summary>
    [HttpGet]
    public async Task<IActionResult> Dashboard(
        [FromQuery] Guid? websiteId,
        [FromQuery] ProblemSource? source,
        [FromQuery] string? category,
        [FromQuery] ProblemSeverity? severity,
        [FromQuery] ProblemStatus? status,
        [FromQuery] string? search,
        [FromQuery] string? websiteIds,
        [FromQuery] string? sources,
        [FromQuery] string? severities,
        [FromQuery] string? changes,
        [FromQuery] string? workflowStatuses,
        [FromQuery] string? ruleCodes,
        [FromQuery] string? reviewType,
        [FromQuery] string? sort,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25) =>
        Ok(await Mediator.Send(new GetProblemDashboardRequest
        {
            WebsiteId = websiteId,
            Source = source,
            Category = category,
            Severity = severity,
            Status = status,
            Search = search,
            WebsiteIds = websiteIds,
            Sources = sources,
            Severities = severities,
            Changes = changes,
            WorkflowStatuses = workflowStatuses,
            RuleCodes = ruleCodes,
            ReviewType = reviewType,
            Sort = sort,
            Page = page,
            PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Organization-wide counts (by severity, category and change status, top websites, scan coverage) for
    /// the same filters as the list. Cached for about a minute and refreshed when a crawl is classified.</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(
        [FromQuery] Guid? websiteId,
        [FromQuery] ProblemSource? source,
        [FromQuery] string? category,
        [FromQuery] ProblemSeverity? severity,
        [FromQuery] ProblemStatus? status,
        [FromQuery] string? search,
        [FromQuery] string? websiteIds,
        [FromQuery] string? sources,
        [FromQuery] string? severities,
        [FromQuery] string? changes,
        [FromQuery] string? workflowStatuses,
        [FromQuery] string? ruleCodes,
        [FromQuery] string? reviewType,
        CancellationToken ct) =>
        Ok(await Mediator.Send(new GetProblemSummaryRequest
        {
            WebsiteId = websiteId,
            Source = source,
            Category = category,
            Severity = severity,
            Status = status,
            Search = search,
            WebsiteIds = websiteIds,
            Sources = sources,
            Severities = severities,
            Changes = changes,
            WorkflowStatuses = workflowStatuses,
            RuleCodes = ruleCodes,
            ReviewType = reviewType
        }, ct).ConfigureAwait(false));

    /// <summary>Options for the dashboard's filter controls. Safe to cache briefly on the client.</summary>
    [HttpGet("filters")]
    [ResponseCache(Duration = 300, Location = ResponseCacheLocation.Client)]
    public async Task<IActionResult> Filters(CancellationToken ct) =>
        Ok(await Mediator.Send(new GetProblemFiltersRequest(), ct).ConfigureAwait(false));

    /// <summary>Full detail for a single problem. 404s (not 403) for a finding that exists but
    /// belongs to another organization — never confirms another tenant's data exists.</summary>
    [HttpGet("{source}/{findingId:guid}")]
    public async Task<IActionResult> Detail(ProblemSource source, Guid findingId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetProblemDetailRequest { Source = source, FindingId = findingId }, ct)
            .ConfigureAwait(false));
}
