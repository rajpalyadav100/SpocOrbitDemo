using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Performance;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>DG-ON-012 Flow 2: helpers shared by the fix plan and comparison services (baseline resolution, history rows, DTO mapping).</summary>
internal static class PerformanceFixSupport
{
    public static bool IsFinished(string auditStatus) =>
        auditStatus is PerformanceAuditStatuses.Completed or PerformanceAuditStatuses.CompletedWithErrors;

    public static ValidationException Invalid(string field, string message) => new(new Dictionary<string, string[]> { [field] = new[] { message } });

    /// <summary>
    /// The finished audit that is the page's baseline: the given audit (it must be finished and have measured the page) or the page's most recent finished audit with measurements.
    /// 409 when the page has no measurement yet; 404 when the given audit is not the website's.
    /// </summary>
    public static async Task<PerformanceAuditRow> ResolveBaselineAsync(IPerformanceRepository perf, Guid organizationId, Guid websiteId, Guid pageId, Guid? auditId, CancellationToken ct)
    {
        if (auditId is { } id)
        {
            var audit = await perf.GetAuditAsync(organizationId, websiteId, id, ct) ?? throw new NotFoundException("Performance audit", id);
            if (!IsFinished(audit.Status)) throw new ConflictException("The performance audit has not finished yet.");
            var measured = await perf.ListLatestMetricsForPageAsync(organizationId, websiteId, pageId, id, ct);
            if (measured.Count == 0) throw new ConflictException("The performance audit has no measurements for this page.");
            return audit;
        }

        var latest = await perf.ListLatestMetricsForPageAsync(organizationId, websiteId, pageId, null, ct);
        foreach (var candidate in latest.GroupBy(m => m.AuditId).OrderByDescending(g => g.Max(m => m.MeasuredAt)).Select(g => g.Key))
        {
            var audit = await perf.GetAuditAsync(organizationId, websiteId, candidate, ct);
            if (audit is not null && IsFinished(audit.Status)) return audit;
        }
        throw new ConflictException("This page has not been measured yet. Run a performance audit of the page first.");
    }

    public static FixHistoryRow History(FixPlanRow plan, string eventType, Guid? userId, DateTimeOffset now, Guid? itemId = null, string? previousStatus = null, string? newStatus = null,
        Guid? recommendationId = null, string? notes = null) =>
        new()
        {
            Id = Guid.NewGuid(), OrganizationId = plan.OrganizationId, WebsiteId = plan.WebsiteId, CrawlPageId = plan.CrawlPageId, PlanId = plan.Id, ItemId = itemId, EventType = eventType,
            PreviousStatus = previousStatus, NewStatus = newStatus, RecommendationId = recommendationId, BaselineAuditId = plan.BaselineAuditId, Notes = notes, ChangedBy = userId, ChangedAt = now
        };

    public static PerformanceComparisonItemDto ToComparisonItemDto(FixComparisonRow r) =>
        new(r.Id, r.MetricCode, PerformanceClassifier.MetricName(r.MetricCode), r.MeasurementType, r.Device, r.BaselineValue, r.UpdatedValue,
            string.IsNullOrEmpty(PerformanceClassifier.MetricUnit(r.MetricCode)) ? null : PerformanceClassifier.MetricUnit(r.MetricCode), r.Difference, r.ImprovementPercent, r.Outcome,
            r.UnavailableReason, r.BaselineMeasurementType, r.UpdatedMeasurementType, r.BaselineProvider, r.UpdatedProvider, r.BaselineMeasuredAt, r.UpdatedMeasuredAt);

    /// <summary>Groups stored comparison rows into one comparison per baseline/re-audit pair, newest first.</summary>
    public static IReadOnlyList<PerformanceComparisonDto> ToComparisons(IEnumerable<FixComparisonRow> rows, Guid pageId, string pageUrl) =>
        rows.GroupBy(r => (r.BaselineAuditId, r.ReauditId)).Select(g => ToComparison(g.ToList(), pageId, pageUrl)).OrderByDescending(c => c.ComparedAt).ToList();

    public static PerformanceComparisonDto ToComparison(IReadOnlyList<FixComparisonRow> rows, Guid pageId, string pageUrl)
    {
        var first = rows[0];
        var items = rows.OrderBy(r => r.Device, StringComparer.Ordinal).ThenBy(r => r.MeasurementType, StringComparer.Ordinal).ThenBy(r => PerformanceMetricCodes.All.ToList().IndexOf(r.MetricCode)).Select(ToComparisonItemDto).ToList();
        var comparable = items.Count(i => i.Outcome != PerformanceComparisonOutcomes.Unavailable);
        return new PerformanceComparisonDto(pageId, pageUrl, first.BaselineAuditId, first.ReauditId, rows.Select(r => r.PlanId).FirstOrDefault(p => p is not null), rows.Max(r => r.ComparedAt),
            items.Count(i => i.Outcome == PerformanceComparisonOutcomes.Improved), items.Count(i => i.Outcome == PerformanceComparisonOutcomes.Regressed),
            items.Count(i => i.Outcome == PerformanceComparisonOutcomes.Unchanged), items.Count - comparable,
            comparable == 0 ? "No comparable baseline and updated measurements are available for this page." : null, items);
    }
}
