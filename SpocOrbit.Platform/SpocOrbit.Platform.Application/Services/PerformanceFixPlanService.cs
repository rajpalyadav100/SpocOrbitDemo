using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Performance;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using static SpocOrbit.Platform.Application.Services.PerformanceFixSupport;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// DG-ON-012 Flow 2: page-specific fix plans and checklists. Every call first proves the website belongs to the organization (404 otherwise); the page, baseline audit, recommendations and
/// plan are only reached through that website, and a recommendation that belongs to another page is rejected as not found. Progress is calculated from the items on every read and is never
/// stored or accepted from a client. Plan and item changes are written to an append-only history together with the change itself. The plan is a tracking record only: nothing here changes
/// or deploys the customer's website.
/// </summary>
public sealed class PerformanceFixPlanService : IPerformanceFixPlanService
{
    private const string GuideNotice = "Guidance only. SpocOrbit does not change your website source code or deploy fixes; apply the change in your own codebase.";
    private const string BeforeAfterBase = "Measure the page first (the baseline audit), apply the change in your own codebase, then request a re-audit and compare the metric on the same device and measurement type.";
    private const string EstimateNote = "The provider's estimate of possible savings is not a guaranteed score improvement.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IPerformanceFixPlanRepository _plans;
    private readonly IPerformanceRepository _perf;
    private readonly IWebsiteRepository _websites;
    private readonly IClock _clock;
    private readonly ILogger<PerformanceFixPlanService> _logger;

    public PerformanceFixPlanService(IPerformanceFixPlanRepository plans, IPerformanceRepository perf, IWebsiteRepository websites, IClock clock, ILogger<PerformanceFixPlanService> logger)
    {
        _plans = plans;
        _perf = perf;
        _websites = websites;
        _clock = clock;
        _logger = logger;
    }

    // ---- plans ----

    public async Task<FixPlanDto> CreatePlanAsync(Guid organizationId, Guid userId, Guid websiteId, Guid pageId, FixPlanCreateInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var page = await _perf.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);
        var baseline = await ResolveBaselineAsync(_perf, organizationId, websiteId, pageId, input.BaselineAuditId, ct);

        var now = _clock.UtcNow;
        var plan = new FixPlanRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = websiteId, CrawlPageId = pageId, PageUrl = page.Url, BaselineAuditId = baseline.Id,
            TargetScore = input.TargetScore, Title = input.Title.Trim(), Description = Clean(input.Description), Status = PerformanceFixPlanStatuses.Active, CreatedBy = userId, CreatedAt = now, UpdatedAt = now
        };

        // Every recommendation must belong to this page of this website: another page's (or tenant's) recommendation is indistinguishable from a missing one.
        var items = new List<FixPlanItemRow>();
        foreach (var recommendationId in (input.RecommendationIds ?? Array.Empty<Guid>()).Distinct())
        {
            var rec = await _perf.GetRecommendationAsync(organizationId, websiteId, recommendationId, ct);
            if (rec is null || rec.CrawlPageId != pageId) throw new NotFoundException("Recommendation", recommendationId);
            items.Add(ItemFromRecommendation(plan, rec, now));
        }

        var history = new List<FixHistoryRow> { History(plan, PerformanceFixEvents.PlanCreated, userId, now) };
        history.AddRange(items.Select(i => History(plan, PerformanceFixEvents.ItemAdded, userId, now, i.Id, null, i.Status, i.RecommendationId)));
        await _plans.CreatePlanAsync(plan, items, history, ct);

        _logger.LogInformation("Performance fix plan {PlanId} created for page {PageId} of website {WebsiteId} with {Items} item(s)", plan.Id, pageId, websiteId, items.Count);
        return ToPlanDto(plan, items);
    }

    public async Task<PagedResult<FixPlanListItemDto>> ListPlansAsync(Guid organizationId, Guid websiteId, Guid? pageId, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var (rows, total) = await _plans.ListPlansAsync(organizationId, websiteId, pageId, PerformanceValidation.Canonical(status, PerformanceFixPlanStatuses.All), req.Offset, req.PageSize, ct);
        var items = rows.Select(r => new FixPlanListItemDto(r.Id, r.WebsiteId, r.CrawlPageId, r.PageUrl, r.BaselineAuditId, r.TargetScore, r.Title, r.Status, r.ItemsTotal, r.ItemsCompleted,
            Percent(r.ItemsCompleted, r.ItemsTotal), r.CreatedAt, r.UpdatedAt)).ToList();
        return new PagedResult<FixPlanListItemDto>(items, req.Page, req.PageSize, total);
    }

    public async Task<FixPlanDto> GetPlanAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var plan = await LoadPlanAsync(organizationId, websiteId, planId, ct);
        return ToPlanDto(plan, await _plans.ListItemsAsync(organizationId, planId, ct));
    }

    public async Task<FixPlanDto> UpdatePlanAsync(Guid organizationId, Guid userId, Guid websiteId, Guid planId, FixPlanUpdateInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var plan = await LoadPlanAsync(organizationId, websiteId, planId, ct);
        if (plan.Status == PerformanceFixPlanStatuses.Archived) throw new ConflictException("An archived plan is read-only.");

        var items = await _plans.ListItemsAsync(organizationId, planId, ct);
        var newStatus = string.IsNullOrWhiteSpace(input.Status) ? plan.Status : PerformanceValidation.Canonical(input.Status, PerformanceFixPlanStatuses.All) ?? throw Invalid("status", "Unknown plan status.");
        if (newStatus == PerformanceFixPlanStatuses.Completed && items.Any(i => i.Status is PerformanceFixItemStatuses.Pending or PerformanceFixItemStatuses.InProgress or PerformanceFixItemStatuses.Blocked))
            throw new ConflictException("Complete or defer every checklist item before completing the plan.");

        var now = _clock.UtcNow;
        var title = input.Title.Trim();
        var description = Clean(input.Description);
        var history = new List<FixHistoryRow>();
        if (title != plan.Title || description != plan.Description || input.TargetScore != plan.TargetScore) history.Add(History(plan, PerformanceFixEvents.PlanUpdated, userId, now));
        if (newStatus != plan.Status) history.Add(History(plan, PerformanceFixEvents.PlanStatusChanged, userId, now, null, plan.Status, newStatus));

        plan.Title = title;
        plan.Description = description;
        plan.TargetScore = input.TargetScore;
        plan.Status = newStatus;
        if (history.Count > 0)
        {
            plan.UpdatedAt = now;
            await _plans.UpdatePlanAsync(plan, history, ct);
        }
        return ToPlanDto(plan, items);
    }

    // ---- items ----

    public async Task<FixPlanItemDto> AddItemAsync(Guid organizationId, Guid userId, Guid websiteId, Guid planId, FixPlanItemInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var plan = await LoadMutablePlanAsync(organizationId, websiteId, planId, ct);
        var now = _clock.UtcNow;

        FixPlanItemRow item;
        if (input.RecommendationId is { } recommendationId)
        {
            var rec = await _perf.GetRecommendationAsync(organizationId, websiteId, recommendationId, ct);
            if (rec is null || rec.CrawlPageId != plan.CrawlPageId) throw new NotFoundException("Recommendation", recommendationId);
            item = ItemFromRecommendation(plan, rec, now);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(input.Title)) throw Invalid("title", "A title is required for an item that is not based on a recommendation.");
            item = new FixPlanItemRow { Id = Guid.NewGuid(), OrganizationId = organizationId, PlanId = plan.Id, Priority = "Medium", Status = PerformanceFixItemStatuses.Pending, CreatedAt = now, UpdatedAt = now };
        }

        if (!string.IsNullOrWhiteSpace(input.Title)) item.Title = input.Title.Trim();
        if (input.Description is not null) item.Description = Clean(input.Description);
        if (input.Instructions is not null) item.Instructions = Clean(input.Instructions);
        if (input.Notes is not null) item.Notes = Clean(input.Notes);
        if (!string.IsNullOrWhiteSpace(input.MetricCode)) item.MetricCode = PerformanceValidation.CanonicalMetric(input.MetricCode) ?? throw Invalid("metricCode", "Unknown metric.");
        if (!string.IsNullOrWhiteSpace(input.Priority)) item.Priority = PerformanceValidation.Canonical(input.Priority, PerformanceValidation.Priorities) ?? throw Invalid("priority", "Priority must be Low, Medium or High.");
        if (!string.IsNullOrWhiteSpace(input.Effort)) item.Effort = PerformanceValidation.Canonical(input.Effort, PerformanceValidation.Priorities) ?? throw Invalid("effort", "Effort must be Low, Medium or High.");
        await EnsureAssigneeAsync(organizationId, input.AssignedUserId, ct);
        item.AssignedUserId = input.AssignedUserId;

        if (!await _plans.TryAddItemAsync(item, History(plan, PerformanceFixEvents.ItemAdded, userId, now, item.Id, null, item.Status, item.RecommendationId), ct))
            throw new ConflictException("This recommendation is already on the plan.");
        return ToItemDto(item);
    }

    public async Task<FixPlanItemDto> UpdateItemAsync(Guid organizationId, Guid userId, Guid websiteId, Guid planId, Guid itemId, FixPlanItemUpdateInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var plan = await LoadMutablePlanAsync(organizationId, websiteId, planId, ct);
        var item = await _plans.GetItemAsync(organizationId, planId, itemId, ct) ?? throw new NotFoundException("Checklist item", itemId);

        item.Title = input.Title.Trim();
        item.Description = Clean(input.Description);
        item.Instructions = Clean(input.Instructions);
        item.Notes = Clean(input.Notes);
        if (!string.IsNullOrWhiteSpace(input.Priority)) item.Priority = PerformanceValidation.Canonical(input.Priority, PerformanceValidation.Priorities) ?? throw Invalid("priority", "Priority must be Low, Medium or High.");
        item.Effort = string.IsNullOrWhiteSpace(input.Effort) ? null : PerformanceValidation.Canonical(input.Effort, PerformanceValidation.Priorities) ?? throw Invalid("effort", "Effort must be Low, Medium or High.");
        await EnsureAssigneeAsync(organizationId, input.AssignedUserId, ct);
        item.AssignedUserId = input.AssignedUserId;

        var now = _clock.UtcNow;
        item.UpdatedAt = now;
        await _plans.UpdateItemAsync(item, History(plan, PerformanceFixEvents.ItemUpdated, userId, now, item.Id, null, null, item.RecommendationId, item.Notes), ct);
        return ToItemDto(item);
    }

    public async Task<FixPlanItemDto> UpdateItemStatusAsync(Guid organizationId, Guid userId, Guid websiteId, Guid planId, Guid itemId, FixPlanStatusInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var plan = await LoadMutablePlanAsync(organizationId, websiteId, planId, ct);
        var item = await _plans.GetItemAsync(organizationId, planId, itemId, ct) ?? throw new NotFoundException("Checklist item", itemId);
        var status = PerformanceValidation.Canonical(input.Status, PerformanceFixItemStatuses.All) ?? throw Invalid("status", "Status must be Pending, InProgress, Completed, Blocked or Deferred.");
        if (item.Status == status) return ToItemDto(item); // repeating a request changes nothing and adds no history

        var now = _clock.UtcNow;
        var previous = item.Status;
        item.Status = status;
        if (status == PerformanceFixItemStatuses.InProgress) item.StartedAt ??= now;
        item.CompletedAt = status == PerformanceFixItemStatuses.Completed ? now : null; // leaving Completed clears the date
        var notes = Clean(input.Notes);
        if (notes is not null) item.Notes = notes;
        item.UpdatedAt = now;

        var history = History(plan, PerformanceFixEvents.ItemStatusChanged, userId, now, item.Id, previous, status, item.RecommendationId, notes);
        if (!await _plans.TryChangeItemStatusAsync(item, previous, history, ct))
            throw new ConflictException("The checklist item was changed by someone else. Reload it and try again.");

        _logger.LogInformation("Performance fix item {ItemId} of plan {PlanId} moved from {Previous} to {Status}", itemId, planId, previous, status);
        return ToItemDto(item);
    }

    // ---- progress, history, guide ----

    public async Task<FixPlanProgressDto> GetProgressAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var plan = await LoadPlanAsync(organizationId, websiteId, planId, ct);
        var items = await _plans.ListItemsAsync(organizationId, planId, ct);

        var baseline = await _perf.ListLatestMetricsForPageAsync(organizationId, websiteId, plan.CrawlPageId, plan.BaselineAuditId, ct);
        var latest = await _perf.ListLatestMetricsForPageAsync(organizationId, websiteId, plan.CrawlPageId, null, ct);

        // Impact is only reported from a stored, comparable baseline/re-audit comparison: never from two unrelated numbers.
        var stored = await _plans.ListComparisonsAsync(organizationId, websiteId, plan.CrawlPageId, plan.BaselineAuditId, null, 500, ct);
        var newest = stored.OrderByDescending(c => c.ComparedAt).FirstOrDefault();
        var newestRows = newest is null ? new List<FixComparisonRow>() : stored.Where(c => c.ReauditId == newest.ReauditId).ToList();
        var improvements = newestRows.Where(c => c.Outcome != PerformanceComparisonOutcomes.Unavailable).Select(ToComparisonItemDto).ToList();
        var reason = newest is null ? "No post-fix measurement has been compared yet. Request a re-audit and compare it with the baseline."
            : improvements.Count == 0 ? "The latest re-audit has no measurements that are comparable with the baseline." : null;

        var latestAudit = latest.OrderByDescending(m => m.MeasuredAt).Select(m => (Guid?)m.AuditId).FirstOrDefault() ?? plan.BaselineAuditId;
        var remaining = await _perf.CountIssuesAsync(organizationId, websiteId, plan.CrawlPageId, latestAudit, ct);
        return new FixPlanProgressDto(plan.Id, plan.CrawlPageId, Counts(items), Scores(baseline), Scores(latest), improvements, reason, remaining);
    }

    public async Task<PagedResult<FixPlanHistoryDto>> GetHistoryAsync(Guid organizationId, Guid websiteId, Guid planId, int page, int pageSize, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        _ = await LoadPlanAsync(organizationId, websiteId, planId, ct);
        var req = new PageRequest { Page = page, PageSize = pageSize };
        var (rows, total) = await _plans.ListPlanHistoryAsync(organizationId, planId, req.Offset, req.PageSize, ct);
        var items = rows.Select(h => new FixPlanHistoryDto(h.Id, h.PlanId, h.ItemId, h.EventType, h.PreviousStatus, h.NewStatus, h.RecommendationId, h.AuditId, h.BaselineAuditId, h.AuditEventId, h.Notes, h.ChangedBy, h.ChangedAt)).ToList();
        return new PagedResult<FixPlanHistoryDto>(items, req.Page, req.PageSize, total);
    }

    public async Task<FixItemGuideDto> GetItemGuideAsync(Guid organizationId, Guid websiteId, Guid planId, Guid itemId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        _ = await LoadPlanAsync(organizationId, websiteId, planId, ct);
        var item = await _plans.GetItemAsync(organizationId, planId, itemId, ct) ?? throw new NotFoundException("Checklist item", itemId);

        var rec = item.RecommendationId is { } recommendationId ? await _perf.GetRecommendationAsync(organizationId, websiteId, recommendationId, ct) : null;
        var rule = rec is null ? null : PerformanceRuleCatalog.Find(rec.RuleCode);
        var ai = ReadExplanation(rec?.AiExplanationJson); // a stored explanation only: this read never calls the AI provider or charges credits
        var metric = rec?.MetricCode ?? item.MetricCode;

        var steps = ai is { Steps.Count: > 0 } ? ai.Steps.ToList() : new List<string>();
        if (steps.Count == 0 && !string.IsNullOrWhiteSpace(rule?.Action ?? item.Instructions)) steps.Add((rule?.Action ?? item.Instructions)!);

        var beforeAfter = ai?.ExpectedImpact ?? BeforeAfterBase;
        if (rec is { EstimatedSavingsMs: > 0 } or { EstimatedSavingsBytes: > 0 }) beforeAfter += " " + EstimateNote;

        var validation = new List<string>
        {
            "Apply the change in your own codebase and release it through your normal process.",
            "Request a re-audit of this page from the performance screen.",
            metric is null ? "Compare the re-audit with the baseline; only measurements on the same device and Lab/Field type are compared."
                : $"Compare {PerformanceClassifier.MetricName(metric)} in the re-audit with the baseline; only measurements on the same device and Lab/Field type are compared."
        };

        return new FixItemGuideDto(item.Id, item.RecommendationId, rec?.Description ?? item.Description ?? item.Title,
            rule?.Description ?? "No catalog explanation is available for this item.", metric, steps, ai?.CodeExample, beforeAfter, ai?.Resources ?? Array.Empty<PerformanceResourceDto>(), validation,
            ai is not null, ai is not null, ai is null ? GuideNotice : GuideNotice + " " + PerformanceAiGuidance.Notice);
    }

    // ---- helpers ----

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private async Task<FixPlanRow> LoadPlanAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct) =>
        await _plans.GetPlanAsync(organizationId, websiteId, planId, ct) ?? throw new NotFoundException("Fix plan", planId);

    /// <summary>A plan whose checklist can change: archived and completed plans are read-only until the plan is reopened (status Active).</summary>
    private async Task<FixPlanRow> LoadMutablePlanAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct)
    {
        var plan = await LoadPlanAsync(organizationId, websiteId, planId, ct);
        if (plan.Status is PerformanceFixPlanStatuses.Archived or PerformanceFixPlanStatuses.Completed)
            throw new ConflictException($"The plan is {plan.Status.ToLowerInvariant()}. Reopen it before changing its checklist.");
        return plan;
    }

    private async Task EnsureAssigneeAsync(Guid organizationId, Guid? userId, CancellationToken ct)
    {
        if (userId is { } id && !await _plans.IsOrganizationMemberAsync(organizationId, id, ct)) throw Invalid("assignedUserId", "The assignee must be a member of the organization.");
    }

    private static FixPlanItemRow ItemFromRecommendation(FixPlanRow plan, PerformanceRecommendationRow rec, DateTimeOffset now) =>
        new()
        {
            Id = Guid.NewGuid(), OrganizationId = plan.OrganizationId, PlanId = plan.Id, RecommendationId = rec.Id, Title = rec.Title, Description = rec.Description, MetricCode = rec.MetricCode,
            Priority = rec.Priority, Effort = rec.Effort, Instructions = rec.SuggestedAction, Status = PerformanceFixItemStatuses.Pending, CreatedAt = now, UpdatedAt = now
        };

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int Percent(int completed, int total) => total <= 0 ? 0 : completed * 100 / total;

    private static FixPlanCountsDto Counts(IReadOnlyList<FixPlanItemRow> items)
    {
        int Count(string status) => items.Count(i => i.Status == status);
        return new FixPlanCountsDto(items.Count, Count(PerformanceFixItemStatuses.Pending), Count(PerformanceFixItemStatuses.InProgress), Count(PerformanceFixItemStatuses.Completed),
            Count(PerformanceFixItemStatuses.Blocked), Count(PerformanceFixItemStatuses.Deferred), Percent(Count(PerformanceFixItemStatuses.Completed), items.Count));
    }

    /// <summary>The official Lab score per device from a set of latest metric rows (a device without a score is simply absent).</summary>
    private static IReadOnlyList<FixPlanScoreDto> Scores(IReadOnlyList<PerformanceMetricRow> metrics) =>
        metrics.Where(m => m.MetricCode == PerformanceMetricCodes.Score && m.MeasurementType == nameof(PerformanceMeasurementType.Lab))
            .OrderBy(m => m.Device, StringComparer.Ordinal).Select(m => new FixPlanScoreDto(m.Device, m.MetricValue, m.Rating, m.MeasuredAt, m.AuditId)).ToList();

    private static FixPlanDto ToPlanDto(FixPlanRow p, IReadOnlyList<FixPlanItemRow> items) =>
        new(p.Id, p.OrganizationId, p.WebsiteId, p.CrawlPageId, p.PageUrl, p.BaselineAuditId, p.TargetScore, p.Title, p.Description, p.Status, p.CreatedBy, p.CreatedAt, p.UpdatedAt, Counts(items),
            items.Select(ToItemDto).ToList());

    private static FixPlanItemDto ToItemDto(FixPlanItemRow i) =>
        new(i.Id, i.PlanId, i.RecommendationId, i.Title, i.Description, i.MetricCode, i.Priority, i.Effort, i.Instructions, i.AssignedUserId, i.Status, i.StartedAt, i.CompletedAt, i.Notes, i.CreatedAt, i.UpdatedAt);

    private static PerformanceExplanationDto? ReadExplanation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<PerformanceExplanationDto>(json, Json); }
        catch (JsonException) { return null; }
    }
}
