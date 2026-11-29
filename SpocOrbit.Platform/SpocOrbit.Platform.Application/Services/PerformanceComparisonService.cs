using Microsoft.Extensions.Logging;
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
/// DG-ON-012 Flow 2: re-audit, before/after comparison and the improvement timeline of one page. Every call first proves the website belongs to the organization (404 otherwise). The
/// re-audit goes through <see cref="IPerformanceService"/> (the Flow 1 audit queue, worker, provider quota and plan limit) for the same page on the baseline's devices; the baseline audit and
/// its metrics are never written. A comparison only pairs measurements of the same device and Lab/Field type from the same provider (see <see cref="PerformanceComparator"/>) and is stored once
/// per audit pair as history.
/// </summary>
public sealed class PerformanceComparisonService : IPerformanceComparisonService
{
    private const int TimelineTake = 500;

    private readonly IPerformanceFixPlanRepository _plans;
    private readonly IPerformanceRepository _perf;
    private readonly IPerformanceService _performance;
    private readonly IPagePerformanceProvider _provider;
    private readonly IWebsiteRepository _websites;
    private readonly IClock _clock;
    private readonly ILogger<PerformanceComparisonService> _logger;

    public PerformanceComparisonService(IPerformanceFixPlanRepository plans, IPerformanceRepository perf, IPerformanceService performance, IPagePerformanceProvider provider,
        IWebsiteRepository websites, IClock clock, ILogger<PerformanceComparisonService> logger)
    {
        _plans = plans;
        _perf = perf;
        _performance = performance;
        _provider = provider;
        _websites = websites;
        _clock = clock;
        _logger = logger;
    }

    // ---- re-audit ----

    public async Task<PerformanceAuditDto> RequestReauditAsync(Guid organizationId, Guid userId, Guid websiteId, Guid pageId, PerformanceReauditInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        _ = await _perf.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);

        FixPlanRow? plan = null;
        if (input.FixPlanId is { } planId)
        {
            plan = await _plans.GetPlanAsync(organizationId, websiteId, planId, ct);
            if (plan is null || plan.CrawlPageId != pageId) throw new NotFoundException("Fix plan", planId); // a plan of another page is not this page's plan
        }

        var baseline = plan is null
            ? await ResolveBaselineAsync(_perf, organizationId, websiteId, pageId, null, ct)
            : await ResolveBaselineAsync(_perf, organizationId, websiteId, pageId, plan.BaselineAuditId, ct);
        if (!string.Equals(baseline.Provider, _provider.Name, StringComparison.OrdinalIgnoreCase))
            throw new ConflictException($"The baseline was measured with {baseline.Provider}, which is not the configured provider, so a comparable re-audit cannot be requested.");

        // Same page, same devices as the baseline; quota, entitlement and the one-active-audit rule come from the Flow 1 audit service.
        var devices = baseline.Devices.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var audit = await _performance.AnalyzePageAsync(organizationId, userId, websiteId, pageId, devices, ct);
        if (audit.Targets.All(t => t.PageId != pageId))
            throw new ConflictException("Another performance audit of this website is already queued or running. Request the re-audit when it has finished.");

        // Idempotent on the audit: a repeated request that returns the same queued audit records the event once.
        await _plans.TryAddHistoryAsync(new FixHistoryRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = websiteId, CrawlPageId = pageId, PlanId = plan?.Id, EventType = PerformanceFixEvents.ReauditRequested,
            AuditId = audit.Id, BaselineAuditId = baseline.Id, ChangedBy = userId, ChangedAt = _clock.UtcNow, DedupeKey = $"reaudit:{audit.Id:N}:{pageId:N}"
        }, ct);

        _logger.LogInformation("Performance re-audit {AuditId} requested for page {PageId} of website {WebsiteId} (baseline {BaselineAuditId})", audit.Id, pageId, websiteId, baseline.Id);
        return audit;
    }

    // ---- comparison ----

    public async Task<PerformanceComparisonDto> CreateComparisonAsync(Guid organizationId, Guid userId, Guid websiteId, Guid pageId, PerformanceComparisonInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var page = await _perf.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);

        FixPlanRow? plan = null;
        if (input.FixPlanId is { } planId)
        {
            plan = await _plans.GetPlanAsync(organizationId, websiteId, planId, ct);
            if (plan is null || plan.CrawlPageId != pageId) throw new NotFoundException("Fix plan", planId);
        }

        var baselineId = input.BaselineAuditId ?? plan?.BaselineAuditId ?? throw Invalid("baselineAuditId", "Provide the baseline audit or a fix plan.");
        if (baselineId == input.ReauditId) throw Invalid("reauditId", "The re-audit must be a different audit than the baseline.");

        var baseline = await _perf.GetAuditAsync(organizationId, websiteId, baselineId, ct) ?? throw new NotFoundException("Performance audit", baselineId);
        var reaudit = await _perf.GetAuditAsync(organizationId, websiteId, input.ReauditId, ct) ?? throw new NotFoundException("Performance audit", input.ReauditId);
        if (!IsFinished(baseline.Status) || !IsFinished(reaudit.Status)) throw new ConflictException("Both audits must have finished before they can be compared.");
        if (reaudit.RequestedAt <= baseline.RequestedAt) throw Invalid("reauditId", "The re-audit must have been requested after the baseline audit.");

        // A stored comparison of the pair is returned as it was: history is never recomputed or overwritten.
        var existing = await _plans.ListComparisonsAsync(organizationId, websiteId, pageId, baselineId, input.ReauditId, 500, ct);
        if (existing.Count > 0) return ToComparison(existing, pageId, page.Url);

        var baselineMetrics = await _perf.ListLatestMetricsForPageAsync(organizationId, websiteId, pageId, baselineId, ct);
        var updatedMetrics = await _perf.ListLatestMetricsForPageAsync(organizationId, websiteId, pageId, input.ReauditId, ct);
        var now = _clock.UtcNow;
        var rows = PerformanceComparator.Compare(baselineMetrics, updatedMetrics, () => new FixComparisonRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = websiteId, CrawlPageId = pageId, PlanId = plan?.Id, BaselineAuditId = baselineId, ReauditId = input.ReauditId, CreatedBy = userId, ComparedAt = now
        });

        if (rows.Count == 0)
        {
            // Neither audit measured the page: nothing to store, and the response says why instead of showing zeros.
            return new PerformanceComparisonDto(pageId, page.Url, baselineId, input.ReauditId, plan?.Id, null, 0, 0, 0, 0, "Neither audit has measurements for this page.", Array.Empty<PerformanceComparisonItemDto>());
        }

        await _plans.AddComparisonsAsync(rows, ct);
        await _plans.TryAddHistoryAsync(new FixHistoryRow
        {
            Id = Guid.NewGuid(), OrganizationId = organizationId, WebsiteId = websiteId, CrawlPageId = pageId, PlanId = plan?.Id, EventType = PerformanceFixEvents.ComparisonCreated,
            AuditId = input.ReauditId, BaselineAuditId = baselineId, ChangedBy = userId, ChangedAt = now, DedupeKey = $"compare:{baselineId:N}:{input.ReauditId:N}:{pageId:N}"
        }, ct);

        _logger.LogInformation("Performance comparison stored for page {PageId} of website {WebsiteId}: baseline {BaselineAuditId}, re-audit {ReauditId}, {Rows} metric row(s)", pageId, websiteId, baselineId, input.ReauditId, rows.Count);
        return ToComparison(rows, pageId, page.Url);
    }

    public async Task<IReadOnlyList<PerformanceComparisonDto>> ListComparisonsAsync(Guid organizationId, Guid websiteId, Guid pageId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var page = await _perf.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);
        var rows = await _plans.ListComparisonsAsync(organizationId, websiteId, pageId, null, null, 500, ct);
        return ToComparisons(rows, pageId, page.Url);
    }

    // ---- timeline ----

    public async Task<IReadOnlyList<PerformanceTimelineEventDto>> GetImprovementHistoryAsync(Guid organizationId, Guid websiteId, Guid pageId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var page = await _perf.GetPageAsync(organizationId, websiteId, pageId, ct) ?? throw new NotFoundException("Page", pageId);
        var events = new List<PerformanceTimelineEventDto>();

        // Audits that measured the page: the first is the initial audit, later ones are re-measurements.
        var scores = await _perf.ListMetricHistoryAsync(organizationId, websiteId, pageId, new PerformanceMetricFilter(null, null, nameof(PerformanceMeasurementType.Lab), PerformanceMetricCodes.Score, null, null), 0, TimelineTake, ct);
        var audits = scores.Items.GroupBy(s => s.AuditId).Select(g => (AuditId: g.Key, At: g.Min(s => s.MeasuredAt), Detail: string.Join(", ", g.OrderBy(s => s.Device, StringComparer.Ordinal).Select(s => $"{s.Device} {s.MetricValue:0.#}"))))
            .OrderBy(a => a.At).ToList();
        for (var i = 0; i < audits.Count; i++)
            events.Add(new PerformanceTimelineEventDto(null, i == 0 ? "InitialAudit" : "Audit", audits[i].At, i == 0 ? "Initial performance audit" : "Performance audit", $"Score: {audits[i].Detail}", audits[i].AuditId, null, null, null));

        var issues = await _perf.ListIssuesAsync(organizationId, websiteId, pageId, null, 0, TimelineTake, ct);
        foreach (var g in issues.Items.GroupBy(x => x.AuditId))
            events.Add(new PerformanceTimelineEventDto(null, "IssuesDetected", g.Max(x => x.DetectedAt), "Performance issues detected", $"{g.Count()} issue(s)", g.Key, null, null, null));

        var recommendations = await _perf.ListRecommendationsAsync(organizationId, websiteId, new PerformanceRecommendationFilter(null, pageId, null, null, null, null, null, null), 0, TimelineTake, ct);
        foreach (var g in recommendations.Items.GroupBy(x => x.AuditId))
            events.Add(new PerformanceTimelineEventDto(null, "RecommendationsGenerated", g.Min(x => x.CreatedAt), "Recommendations generated", $"{g.Count()} recommendation(s)", g.Key, null, null, null));

        foreach (var h in await _plans.ListPageHistoryAsync(organizationId, websiteId, pageId, TimelineTake, ct))
            events.Add(new PerformanceTimelineEventDto(h.Id, h.EventType, h.ChangedAt, TitleFor(h), DetailFor(h), h.AuditId, h.PlanId, h.ItemId, null));

        foreach (var c in ToComparisons(await _plans.ListComparisonsAsync(organizationId, websiteId, pageId, null, null, 500, ct), pageId, page.Url))
        {
            var outcome = c.Improved + c.Regressed + c.Unchanged == 0 ? PerformanceComparisonOutcomes.Unavailable
                : c.Regressed > 0 && c.Improved == 0 ? PerformanceComparisonOutcomes.Regressed
                : c.Improved > 0 && c.Regressed == 0 ? PerformanceComparisonOutcomes.Improved
                : c.Improved > 0 ? "Mixed" : PerformanceComparisonOutcomes.Unchanged;
            events.Add(new PerformanceTimelineEventDto(null, "Comparison", c.ComparedAt ?? DateTimeOffset.MinValue, "Before/after comparison",
                $"{c.Improved} improved, {c.Regressed} regressed, {c.Unchanged} unchanged, {c.Unavailable} unavailable", c.ReauditId, c.FixPlanId, null, outcome));
        }

        return events.OrderBy(e => e.At).ThenBy(e => e.Type, StringComparer.Ordinal).ToList();
    }

    // ---- helpers ----

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct) =>
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);

    private static string TitleFor(FixHistoryRow h) => h.EventType switch
    {
        PerformanceFixEvents.PlanCreated => "Fix plan created",
        PerformanceFixEvents.PlanUpdated => "Fix plan updated",
        PerformanceFixEvents.PlanStatusChanged => "Fix plan status changed",
        PerformanceFixEvents.ItemAdded => "Checklist item added",
        PerformanceFixEvents.ItemUpdated => "Checklist item updated",
        PerformanceFixEvents.ItemStatusChanged => h.NewStatus == PerformanceFixItemStatuses.Completed ? "Checklist item completed" : "Checklist item status changed",
        PerformanceFixEvents.ReauditRequested => "Re-audit requested",
        PerformanceFixEvents.ComparisonCreated => "Comparison created",
        _ => h.EventType
    };

    private static string? DetailFor(FixHistoryRow h) =>
        h.PreviousStatus is not null && h.NewStatus is not null && h.PreviousStatus != h.NewStatus ? $"{h.PreviousStatus} to {h.NewStatus}" : null;
}
