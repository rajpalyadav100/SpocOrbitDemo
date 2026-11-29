using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.UpdateIssueReviewStatus;
using SpocOrbit.Platform.Application.Queries.GetIssueHistory;
using SpocOrbit.Platform.Application.Queries.ListIssueLifecycle;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>Body of the review-status call.</summary>
public sealed record UpdateIssueReviewStatusBody(string ReviewStatus);

/// <summary>
/// DG-ON-013 Flow 1: issue lifecycle listing, per-issue history and the user's review decision. The lifecycle classification
/// (New/Persistent/Resolved/Regressed) is automatic; only the review status can be changed here.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/issues")]
[Authorize]
public sealed class IssueLifecycleController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Current lifecycle classification and review status of the website's issues (paged, filterable).</summary>
    [HttpGet("lifecycle")]
    public async Task<IActionResult> List(Guid websiteId, [FromQuery] int page, [FromQuery] int pageSize, [FromQuery] string? classification,
        [FromQuery] string? reviewStatus, [FromQuery] string? search, [FromQuery] string? severity, [FromQuery] string? category,
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] string? sortBy, [FromQuery] string? sortDirection,
        CancellationToken ct) =>
        Ok(await Mediator.Send(new ListIssueLifecycleRequest
        {
            WebsiteId = websiteId, Page = page <= 0 ? 1 : page, PageSize = pageSize <= 0 ? 25 : pageSize,
            Classification = classification, ReviewStatus = reviewStatus, Search = search,
            // Design gap 6
            Severity = severity, Category = category, From = from, To = to, SortBy = sortBy, SortDirection = sortDirection
        }, ct).ConfigureAwait(false));

    /// <summary>Transition history of one issue.</summary>
    [HttpGet("{findingId:guid}/history")]
    public async Task<IActionResult> History(Guid websiteId, Guid findingId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetIssueHistoryRequest { WebsiteId = websiteId, FindingId = findingId }, ct).ConfigureAwait(false));

    /// <summary>Sets the user's review status; the change and the actor are recorded in the issue history.</summary>
    [HttpPatch("{findingId:guid}/review-status")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateReviewStatus(Guid websiteId, Guid findingId, [FromBody] UpdateIssueReviewStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdateIssueReviewStatusRequest { WebsiteId = websiteId, FindingId = findingId, ReviewStatus = body.ReviewStatus }, ct)
            .ConfigureAwait(false));
}
