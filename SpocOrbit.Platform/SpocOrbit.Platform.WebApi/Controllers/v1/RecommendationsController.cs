using Asp.Versioning;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SpocOrbit.Platform.Application.Commands.ApproveRecommendation;
using SpocOrbit.Platform.Application.Commands.BulkRecommendationActions;
using SpocOrbit.Platform.Application.Commands.CompleteRecommendation;
using SpocOrbit.Platform.Application.Commands.CreateRecommendation;
using SpocOrbit.Platform.Application.Commands.DeleteRecommendation;
using SpocOrbit.Platform.Application.Commands.DismissRecommendation;
using SpocOrbit.Platform.Application.Commands.ExplainRecommendation;
using SpocOrbit.Platform.Application.Commands.GenerateAiSuggestion;
using SpocOrbit.Platform.Application.Commands.GenerateRuleRecommendations;
using SpocOrbit.Platform.Application.Commands.RestoreRecommendationVersion;
using SpocOrbit.Platform.Application.Commands.ReviewRecommendation;
using SpocOrbit.Platform.Application.Commands.UpdateRecommendation;
using SpocOrbit.Platform.Application.Commands.UpdateRecommendationSettings;
using SpocOrbit.Platform.Application.Queries.CompareRecommendationVersions;
using SpocOrbit.Platform.Application.Queries.CopyRecommendation;
using SpocOrbit.Platform.Application.Queries.ExportRecommendations;
using SpocOrbit.Platform.Application.Queries.GetAiUsage;
using SpocOrbit.Platform.Application.Queries.GetPageEvidence;
using SpocOrbit.Platform.Application.Queries.GetRecommendation;
using SpocOrbit.Platform.Application.Queries.GetRecommendationEvidence;
using SpocOrbit.Platform.Application.Queries.GetRecommendationOverview;
using SpocOrbit.Platform.Application.Queries.GetRecommendationRelatedIssues;
using SpocOrbit.Platform.Application.Queries.GetRecommendationSettings;
using SpocOrbit.Platform.Application.Queries.GetRecommendationVersion;
using SpocOrbit.Platform.Application.Queries.ListAiUsageHistory;
using SpocOrbit.Platform.Application.Queries.ListRecommendationActivity;
using SpocOrbit.Platform.Application.Queries.ListRecommendations;
using SpocOrbit.Platform.Application.Queries.ListRecommendationVersions;
using SpocOrbit.Platform.WebApi.Results;

namespace SpocOrbit.Platform.WebApi.Controllers.v1;

/// <summary>
/// Page optimization recommendations and AI assistance (BE-ON-011), website-scoped like the other On-Page SEO modules. Tenant-scoped: the organization always
/// comes from the JWT, and every website, recommendation, finding, audit and version id is verified against it (404 otherwise). Reads, create, edit, review,
/// complete and copy need the OrgMember policy; approving, dismissing, deleting, bulk actions and settings changes need OrgAdmin (combined with the class-level
/// policy). Approval only changes the recommendation state: nothing on the live website is ever published or modified, and AI output is always a suggestion.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/websites/{websiteId:guid}/recommendations")]
[Authorize(Policy = "OrgMember")]
public sealed class RecommendationsController : ControllerBase
{
    private ISender? _mediator;
    private ISender Mediator => _mediator ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Body of the rule-generation call.</summary>
    public sealed record GenerateRulesBody(Guid AuditId);

    /// <summary>Body of the approve call.</summary>
    public sealed record ApproveBody(bool CreateFixTask);

    /// <summary>Body of the review call: InReview (default) or Pending.</summary>
    public sealed record ReviewBody(string? Status);

    /// <summary>Body of the bulk call.</summary>
    public sealed record BulkBody(string Action, List<Guid>? Ids, string? Priority, string? Status);

    /// <summary>Body of the version comparison.</summary>
    public sealed record CompareBody(Guid FromVersionId, Guid ToVersionId);

    // ---- overview / list / export ----

    /// <summary>Dashboard KPIs, type and priority distribution, key insights and the AI usage summary for one website (optionally one audit).</summary>
    [HttpGet("overview")]
    public async Task<IActionResult> Overview(Guid websiteId, [FromQuery] Guid? auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetRecommendationOverviewRequest { WebsiteId = websiteId, AuditId = auditId }, ct).ConfigureAwait(false));

    /// <summary>Server-side paged recommendations with filters (type, priority, status, source, tag, dates, search) and sorting; each item lists the caller's allowed actions.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        Guid websiteId,
        [FromQuery] Guid? auditId,
        [FromQuery] string? search,
        [FromQuery] string? type,
        [FromQuery] string? priority,
        [FromQuery] string? status,
        [FromQuery] string? source,
        [FromQuery] DateTimeOffset? dateFrom,
        [FromQuery] DateTimeOffset? dateTo,
        [FromQuery] string? tag,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDirection,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListRecommendationsRequest
        {
            WebsiteId = websiteId, AuditId = auditId, Search = search, Type = type, Priority = priority, Status = status, Source = source, DateFrom = dateFrom, DateTo = dateTo, Tag = tag,
            SortBy = sortBy, SortDirection = sortDirection, PageNumber = pageNumber, PageSize = pageSize
        }, ct).ConfigureAwait(false));

    /// <summary>Streams a CSV of the recommendations matching the list filters (at most 5,000 rows).</summary>
    [HttpGet("export")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> Export(
        Guid websiteId,
        [FromQuery] Guid? auditId,
        [FromQuery] string? search,
        [FromQuery] string? type,
        [FromQuery] string? priority,
        [FromQuery] string? status,
        [FromQuery] string? source,
        [FromQuery] DateTimeOffset? dateFrom,
        [FromQuery] DateTimeOffset? dateTo,
        [FromQuery] string? tag,
        CancellationToken ct)
    {
        var export = await Mediator.Send(new ExportRecommendationsRequest
        {
            WebsiteId = websiteId, AuditId = auditId, Search = search, Type = type, Priority = priority, Status = status, Source = source, DateFrom = dateFrom, DateTo = dateTo, Tag = tag
        }, ct).ConfigureAwait(false);
        return new CsvStreamResult(export.FileName, export.WriteAsync);
    }

    /// <summary>Evidence and findings for a page that has no recommendation yet (the create form). The URL must be on the website's domain.</summary>
    [HttpGet("evidence")]
    public async Task<IActionResult> PageEvidence(Guid websiteId, [FromQuery] string pageUrl, [FromQuery] Guid? auditId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetPageEvidenceRequest { WebsiteId = websiteId, PageUrl = pageUrl, AuditId = auditId }, ct).ConfigureAwait(false));

    // ---- CRUD ----

    /// <summary>
    /// Creates a recommendation (also how a generated AI suggestion is saved explicitly). The server sets the source; Rule is reserved for the system.
    /// GAP-31: the optional Idempotency-Key header makes a retry return the first result instead of creating a duplicate.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create(Guid websiteId, [FromBody] CreateRecommendationRequest body, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        body.WebsiteId = websiteId;
        body.IdempotencyKey ??= idempotencyKey;
        return Ok(await Mediator.Send(body, ct).ConfigureAwait(false));
    }

    /// <summary>Recommendation detail with the allowed actions and statuses for the caller.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetRecommendationRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>Replaces the editable content (Pending/InReview only) and appends a version. A status change must be an allowed transition.</summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid websiteId, Guid id, [FromBody] UpdateRecommendationRequest body, CancellationToken ct)
    {
        body.WebsiteId = websiteId;
        body.Id = id;
        return Ok(await Mediator.Send(body, ct).ConfigureAwait(false));
    }

    /// <summary>Soft-deletes a Pending or Dismissed recommendation; its history is retained. Owner/admin only.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Delete(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new DeleteRecommendationRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>Deterministically generates recommendations from the findings and page facts of a completed audit. Idempotent; with an Idempotency-Key a retry returns the first result (GAP-31).</summary>
    [HttpPost("generate-rules")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> GenerateRules(Guid websiteId, [FromBody] GenerateRulesBody body, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        Ok(await Mediator.Send(new GenerateRuleRecommendationsRequest { WebsiteId = websiteId, AuditId = body.AuditId, IdempotencyKey = idempotencyKey }, ct).ConfigureAwait(false));

    // ---- workflow actions ----

    /// <summary>Approves the recommendation (state change only; optionally creates a Fix Center task). Owner/admin only. 409 for an invalid transition.</summary>
    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Approve(Guid websiteId, Guid id, [FromBody] ApproveBody? body, CancellationToken ct) =>
        Ok(await Mediator.Send(new ApproveRecommendationRequest { WebsiteId = websiteId, Id = id, CreateFixTask = body?.CreateFixTask ?? false }, ct).ConfigureAwait(false));

    /// <summary>Dismisses the recommendation. Owner/admin only.</summary>
    [HttpPost("{id:guid}/dismiss")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Dismiss(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new DismissRecommendationRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>Moves the recommendation into review (or back to Pending).</summary>
    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> Review(Guid websiteId, Guid id, [FromBody] ReviewBody? body, CancellationToken ct) =>
        Ok(await Mediator.Send(new ReviewRecommendationRequest { WebsiteId = websiteId, Id = id, Status = body?.Status }, ct).ConfigureAwait(false));

    /// <summary>Marks an Approved recommendation as completed.</summary>
    [HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new CompleteRecommendationRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>Returns the copyable text (a read operation exposed as POST).</summary>
    [HttpPost("{id:guid}/copy")]
    public async Task<IActionResult> Copy(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new CopyRecommendationRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>Approve, dismiss, change priority or change status for selected recommendations, with one result per id. Owner/admin only. Idempotent per Idempotency-Key (GAP-31).</summary>
    [HttpPost("bulk-actions")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> Bulk(Guid websiteId, [FromBody] BulkBody body, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        Ok(await Mediator.Send(new BulkRecommendationActionsRequest
        {
            WebsiteId = websiteId, Action = body.Action, Ids = body.Ids ?? new List<Guid>(), Priority = body.Priority, Status = body.Status, IdempotencyKey = idempotencyKey
        }, ct).ConfigureAwait(false));

    // ---- evidence / related issues / activity ----

    /// <summary>Supporting page facts and SEO evidence.</summary>
    [HttpGet("{id:guid}/evidence")]
    public async Task<IActionResult> Evidence(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetRecommendationEvidenceRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>Linked SEO findings and their current statuses.</summary>
    [HttpGet("{id:guid}/related-issues")]
    public async Task<IActionResult> RelatedIssues(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetRecommendationRelatedIssuesRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>The audit trail of the recommendation.</summary>
    [HttpGet("{id:guid}/activity")]
    public async Task<IActionResult> Activity(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListRecommendationActivityRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    // ---- versions ----

    /// <summary>All versions of the recommendation, newest first; the current version is flagged.</summary>
    [HttpGet("{id:guid}/versions")]
    public async Task<IActionResult> Versions(Guid websiteId, Guid id, CancellationToken ct) =>
        Ok(await Mediator.Send(new ListRecommendationVersionsRequest { WebsiteId = websiteId, Id = id }, ct).ConfigureAwait(false));

    /// <summary>One specific version.</summary>
    [HttpGet("{id:guid}/versions/{versionId:guid}")]
    public async Task<IActionResult> Version(Guid websiteId, Guid id, Guid versionId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetRecommendationVersionRequest { WebsiteId = websiteId, Id = id, VersionId = versionId }, ct).ConfigureAwait(false));

    /// <summary>Field-level comparison of two versions.</summary>
    [HttpPost("{id:guid}/versions/compare")]
    public async Task<IActionResult> Compare(Guid websiteId, Guid id, [FromBody] CompareBody body, CancellationToken ct) =>
        Ok(await Mediator.Send(new CompareRecommendationVersionsRequest { WebsiteId = websiteId, Id = id, FromVersionId = body.FromVersionId, ToVersionId = body.ToVersionId }, ct).ConfigureAwait(false));

    /// <summary>Restores historical content as a NEW current version; the historical version is never modified. Idempotent per Idempotency-Key (GAP-31).</summary>
    [HttpPost("{id:guid}/versions/{versionId:guid}/restore")]
    public async Task<IActionResult> Restore(Guid websiteId, Guid id, Guid versionId, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        Ok(await Mediator.Send(new RestoreRecommendationVersionRequest { WebsiteId = websiteId, Id = id, VersionId = versionId, IdempotencyKey = idempotencyKey }, ct).ConfigureAwait(false));

    // ---- AI ----

    /// <summary>Generates an AI SUGGESTION (isSuggestion is always true; nothing is saved, approved or published). The optional Idempotency-Key header makes a retry free. 402 when the plan or daily limit is reached.</summary>
    [HttpPost("ai/generate")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> AiGenerate(Guid websiteId, [FromBody] GenerateAiSuggestionRequest body, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct)
    {
        body.WebsiteId = websiteId;
        body.IdempotencyKey ??= idempotencyKey;
        return Ok(await Mediator.Send(body, ct).ConfigureAwait(false));
    }

    /// <summary>AI explanation of an existing recommendation (suggestion only).</summary>
    [HttpPost("{id:guid}/ai/explain")]
    [EnableRateLimiting("expensive")]
    public async Task<IActionResult> AiExplain(Guid websiteId, Guid id, [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey, CancellationToken ct) =>
        Ok(await Mediator.Send(new ExplainRecommendationRequest { WebsiteId = websiteId, Id = id, IdempotencyKey = idempotencyKey }, ct).ConfigureAwait(false));

    /// <summary>AI plan, credits (total, used, remaining, percent), reset date and usage by feature.</summary>
    [HttpGet("ai/usage")]
    public async Task<IActionResult> AiUsage(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetAiUsageRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>Paged AI usage history with an optional date range.</summary>
    [HttpGet("ai/usage/history")]
    public async Task<IActionResult> AiUsageHistory(Guid websiteId, [FromQuery] DateTimeOffset? dateFrom, [FromQuery] DateTimeOffset? dateTo, CancellationToken ct,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        Ok(await Mediator.Send(new ListAiUsageHistoryRequest { WebsiteId = websiteId, DateFrom = dateFrom, DateTo = dateTo, PageNumber = pageNumber, PageSize = pageSize }, ct).ConfigureAwait(false));

    // ---- settings ----

    /// <summary>The organization's recommendation settings (defaults when none are saved). Contains no secrets; canEdit reflects the caller's role.</summary>
    [HttpGet("settings")]
    public async Task<IActionResult> Settings(Guid websiteId, CancellationToken ct) =>
        Ok(await Mediator.Send(new GetRecommendationSettingsRequest { WebsiteId = websiteId }, ct).ConfigureAwait(false));

    /// <summary>Saves the settings, validated against the plan and the provider configuration. Owner/admin only.</summary>
    [HttpPut("settings")]
    [Authorize(Policy = "OrgAdmin")]
    public async Task<IActionResult> UpdateSettings(Guid websiteId, [FromBody] UpdateRecommendationSettingsRequest body, CancellationToken ct)
    {
        body.WebsiteId = websiteId;
        return Ok(await Mediator.Send(body, ct).ConfigureAwait(false));
    }
}
