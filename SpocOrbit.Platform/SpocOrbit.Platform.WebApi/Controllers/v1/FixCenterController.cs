using Asp.Versioning;
using SpocOrbit.Platform.Application.Queries.GetFixCenterSummary;
using SpocOrbit.Platform.Application.Queries.GetFixGroup;
using SpocOrbit.Platform.Application.Queries.ListFixGroups;
using SpocOrbit.Platform.Application.Queries.ListReviewMarks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Fix Center overview (BE-FIX-001): fixable problems grouped by rule, and the organization's review marks.
/// Read-only; every query is scoped to the caller's organization.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/fix-center")]
[Authorize]
public sealed class FixCenterController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Counts over current problems that have a suggested fix (by typical confidence, fix type, category, review need).</summary>
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] Guid? websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetFixCenterSummaryRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>One row per rule that has current problems. Multi-value filters are comma-separated.</summary>
    [HttpGet("groups")]
    public async Task<IActionResult> Groups(
        [FromQuery] Guid? websiteId, [FromQuery] string? category, [FromQuery] string? confidence, [FromQuery] string? fixType,
        [FromQuery] string? review, [FromQuery] string? q, [FromQuery] string? sort, CancellationToken ct,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        Ok(await Mediator.Send(new ListFixGroupsRequest
        {
            WebsiteId = websiteId, Category = category, Confidence = confidence, FixType = fixType, Review = review, Q = q,
            Sort = sort, Page = page, PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Rule-level guidance plus a page of the current problems for that rule.</summary>
    [HttpGet("groups/{ruleCode}")]
    public async Task<IActionResult> Group(string ruleCode, [FromQuery] Guid? websiteId, CancellationToken ct,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        Ok(await Mediator.Send(new GetFixGroupRequest { RuleCode = ruleCode, WebsiteId = websiteId, Page = page, PageSize = pageSize }, ct)
            .ConfigureAwait(false));

    /// <summary>Review marks of the organization, newest first. <c>assignee</c> is <c>me</c> or a user id.</summary>
    [HttpGet("review-marks")]
    public async Task<IActionResult> ReviewMarks([FromQuery] Guid? websiteId, [FromQuery] string? assignee, [FromQuery] string? state,
        CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 25) =>
        Ok(await Mediator.Send(new ListReviewMarksRequest
        {
            WebsiteId = websiteId, Assignee = assignee, State = state, Page = page, PageSize = pageSize
        }, ct).ConfigureAwait(false));
}
