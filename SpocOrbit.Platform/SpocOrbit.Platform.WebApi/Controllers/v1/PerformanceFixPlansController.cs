using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using SpocOrbit.Platform.Application.Commands.AddPerformanceFixPlanItem;
using SpocOrbit.Platform.Application.Commands.CreatePerformanceComparison;
using SpocOrbit.Platform.Application.Commands.CreatePerformanceFixPlan;
using SpocOrbit.Platform.Application.Commands.RequestPerformanceReaudit;
using SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixItemStatus;
using SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixPlan;
using SpocOrbit.Platform.Application.Commands.UpdatePerformanceFixPlanItem;
using SpocOrbit.Platform.Application.Queries.GetPerformanceFixItemGuide;
using SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlan;
using SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlanHistory;
using SpocOrbit.Platform.Application.Queries.GetPerformanceFixPlanProgress;
using SpocOrbit.Platform.Application.Queries.GetPerformancePageImprovementHistory;
using SpocOrbit.Platform.Application.Queries.ListPerformanceComparisons;
using SpocOrbit.Platform.Application.Queries.ListPerformanceFixPlans;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Page-wise fix plans, implementation tracking, re-audit and before/after comparison (DG-ON-012 Flow 2), under the same <c>websites/{websiteId}/performance</c> prefix as the Flow 1 endpoints
/// (the story's <c>/on-page-seo/performance</c> routes follow the existing convention). Tenant-scoped: the website and everything reached through it (page, plan, item, audit, recommendation)
/// must belong to the caller's organization (404 otherwise). A plan is a tracking record and a guide is guidance: nothing here changes or deploys the customer's website.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/performance")]
[Authorize]
public sealed class PerformanceFixPlansController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of the create plan request. The baseline audit defaults to the page's latest finished audit.</summary>
    public sealed record CreateFixPlanBody(string Title, string? Description, decimal? TargetScore, Guid? BaselineAuditId, List<Guid>? RecommendationIds);

    /// <summary>Body of the update plan request.</summary>
    public sealed record UpdateFixPlanBody(string Title, string? Description, decimal? TargetScore, string? Status);

    /// <summary>Body of the add checklist item request: a <c>recommendationId</c> of the plan's page, or a manual <c>title</c>.</summary>
    public sealed record AddFixPlanItemBody(Guid? RecommendationId, string? Title, string? Description, string? MetricCode, string? Priority, string? Effort, string? Instructions, Guid? AssignedUserId, string? Notes);

    /// <summary>Body of the update checklist item request.</summary>
    public sealed record UpdateFixPlanItemBody(string Title, string? Description, string? Priority, string? Effort, string? Instructions, Guid? AssignedUserId, string? Notes);

    /// <summary>Body of the item status request.</summary>
    public sealed record UpdateFixItemStatusBody(string Status, string? Notes);

    /// <summary>Body of the re-audit request.</summary>
    public sealed record ReauditBody(Guid? FixPlanId);

    /// <summary>Body of the comparison request: the finished re-audit, plus the baseline audit or a plan that carries it.</summary>
    public sealed record CreateComparisonBody(Guid ReauditId, Guid? BaselineAuditId, Guid? FixPlanId);

    // ---- plans ----

    /// <summary>Creates a fix plan for one page with the selected recommendations as checklist items. 201 with the plan; 404 for a recommendation of another page; 409 when the page has not been measured.</summary>
    [HttpPost("pages/{pageId:guid}/fix-plans")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> CreatePlan(Guid websiteId, Guid pageId, [FromBody] CreateFixPlanBody body, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await Mediator.Send(new CreatePerformanceFixPlanRequest
        {
            WebsiteId = websiteId, PageId = pageId, Title = body.Title, Description = body.Description, TargetScore = body.TargetScore, BaselineAuditId = body.BaselineAuditId, RecommendationIds = body.RecommendationIds
        }, ct).ConfigureAwait(false));

    /// <summary>The website's fix plans with checklist progress; filter by page and status.</summary>
    [HttpGet("fix-plans")]
    public async Task<IActionResult> Plans(Guid websiteId, [FromQuery] Guid? pageId, [FromQuery] string? status, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListPerformanceFixPlansRequest { WebsiteId = websiteId, PageId = pageId, Status = status, Page = pageNumber, PageSize = pageSize }, ct).ConfigureAwait(false));

    /// <summary>One fix plan with its checklist items and progress (calculated from the items).</summary>
    [HttpGet("fix-plans/{planId:guid}")]
    public async Task<IActionResult> Plan(Guid websiteId, Guid planId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformanceFixPlanRequest { WebsiteId = websiteId, PlanId = planId }, ct).ConfigureAwait(false));

    /// <summary>Edits the plan (title, description, target score, status). 409 for an archived plan or when completing it with open items.</summary>
    [HttpPut("fix-plans/{planId:guid}")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdatePlan(Guid websiteId, Guid planId, [FromBody] UpdateFixPlanBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdatePerformanceFixPlanRequest { WebsiteId = websiteId, PlanId = planId, Title = body.Title, Description = body.Description, TargetScore = body.TargetScore, Status = body.Status }, ct).ConfigureAwait(false));

    // ---- checklist ----

    /// <summary>Adds a checklist item (from a recommendation of the plan's page, or manual). 409 when the recommendation is already on the plan.</summary>
    [HttpPost("fix-plans/{planId:guid}/items")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> AddItem(Guid websiteId, Guid planId, [FromBody] AddFixPlanItemBody body, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await Mediator.Send(new AddPerformanceFixPlanItemRequest
        {
            WebsiteId = websiteId, PlanId = planId, RecommendationId = body.RecommendationId, Title = body.Title, Description = body.Description, MetricCode = body.MetricCode, Priority = body.Priority,
            Effort = body.Effort, Instructions = body.Instructions, AssignedUserId = body.AssignedUserId, Notes = body.Notes
        }, ct).ConfigureAwait(false));

    /// <summary>Edits a checklist item (title, description, priority, effort, guidance, assignee, notes).</summary>
    [HttpPut("fix-plans/{planId:guid}/items/{itemId:guid}")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateItem(Guid websiteId, Guid planId, Guid itemId, [FromBody] UpdateFixPlanItemBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdatePerformanceFixPlanItemRequest
        {
            WebsiteId = websiteId, PlanId = planId, ItemId = itemId, Title = body.Title, Description = body.Description, Priority = body.Priority, Effort = body.Effort, Instructions = body.Instructions,
            AssignedUserId = body.AssignedUserId, Notes = body.Notes
        }, ct).ConfigureAwait(false));

    /// <summary>Changes an item's implementation status (Pending, InProgress, Completed, Blocked, Deferred); the change is recorded in the plan history.</summary>
    [HttpPatch("fix-plans/{planId:guid}/items/{itemId:guid}/status")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> UpdateItemStatus(Guid websiteId, Guid planId, Guid itemId, [FromBody] UpdateFixItemStatusBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new UpdatePerformanceFixItemStatusRequest { WebsiteId = websiteId, PlanId = planId, ItemId = itemId, Status = body.Status, Notes = body.Notes }, ct).ConfigureAwait(false));

    /// <summary>Checklist counters and completion percentage, baseline and latest scores, comparable metric improvements (or why none is available) and remaining issues.</summary>
    [HttpGet("fix-plans/{planId:guid}/progress")]
    public async Task<IActionResult> Progress(Guid websiteId, Guid planId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformanceFixPlanProgressRequest { WebsiteId = websiteId, PlanId = planId }, ct).ConfigureAwait(false));

    /// <summary>The plan's implementation history (plan and checklist changes, re-audits, comparisons), newest first.</summary>
    [HttpGet("fix-plans/{planId:guid}/history")]
    public async Task<IActionResult> History(Guid websiteId, Guid planId, CancellationToken ct, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new GetPerformanceFixPlanHistoryRequest { WebsiteId = websiteId, PlanId = planId, Page = pageNumber, PageSize = pageSize }, ct).ConfigureAwait(false));

    /// <summary>Technical implementation guide of a checklist item. Uses the stored explanation only: no AI call and no credits. Guidance only; nothing is applied to the website.</summary>
    [HttpGet("fix-plans/{planId:guid}/items/{itemId:guid}/guide")]
    public async Task<IActionResult> Guide(Guid websiteId, Guid planId, Guid itemId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformanceFixItemGuideRequest { WebsiteId = websiteId, PlanId = planId, ItemId = itemId }, ct).ConfigureAwait(false));

    // ---- re-audit and comparison ----

    /// <summary>Queues a new performance audit of the same page on the baseline's devices. 202 with the audit; 402 when the plan limit is reached; 409 without a baseline or while another audit runs.</summary>
    [HttpPost("pages/{pageId:guid}/reaudit")]
    [Authorize(Policy = "OrgMember")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Reaudit(Guid websiteId, Guid pageId, [FromBody] ReauditBody? body, CancellationToken ct) =>
        Accepted(await Mediator.Send(new RequestPerformanceReauditRequest { WebsiteId = websiteId, PageId = pageId, FixPlanId = body?.FixPlanId }, ct).ConfigureAwait(false));

    /// <summary>The page's stored before/after comparisons, newest first.</summary>
    [HttpGet("pages/{pageId:guid}/comparisons")]
    public async Task<IActionResult> Comparisons(Guid websiteId, Guid pageId, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListPerformanceComparisonsRequest { WebsiteId = websiteId, PageId = pageId }, ct).ConfigureAwait(false));

    /// <summary>Compares a finished re-audit with the baseline. Only the same device, Lab/Field type and provider are compared; anything else is returned as unavailable with a reason.</summary>
    [HttpPost("pages/{pageId:guid}/comparisons")]
    [Authorize(Policy = "OrgMember")]
    public async Task<IActionResult> CreateComparison(Guid websiteId, Guid pageId, [FromBody] CreateComparisonBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new CreatePerformanceComparisonRequest { WebsiteId = websiteId, PageId = pageId, ReauditId = body.ReauditId, BaselineAuditId = body.BaselineAuditId, FixPlanId = body.FixPlanId }, ct).ConfigureAwait(false));

    /// <summary>The page's improvement timeline: audits, issues, recommendations, plan and checklist changes, re-audits and comparisons, oldest first.</summary>
    [HttpGet("pages/{pageId:guid}/improvement-history")]
    public async Task<IActionResult> ImprovementHistory(Guid websiteId, Guid pageId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPerformancePageImprovementHistoryRequest { WebsiteId = websiteId, PageId = pageId }, ct).ConfigureAwait(false));
}
