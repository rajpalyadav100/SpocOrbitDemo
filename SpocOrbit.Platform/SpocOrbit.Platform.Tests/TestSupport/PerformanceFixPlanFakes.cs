using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;

namespace SpocOrbit.Platform.Tests.TestSupport;

/// <summary>DG-ON-012 Flow 2: a clock that moves forward one minute per read, so audits requested later have a later request time.</summary>
internal sealed class TickingClock : IClock
{
    private DateTimeOffset _now = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

    public DateTimeOffset UtcNow
    {
        get
        {
            _now = _now.AddMinutes(1);
            return _now;
        }
    }
}

/// <summary>In-memory fix plan store with the same contract as the SQL repository: every read filters organization (and website), one checklist item per recommendation and plan, the status only
/// moves from the status the caller read, history is append-only with an idempotent dedupe key, and a comparison row exists once per audit pair, page, device, type and metric.</summary>
internal sealed class FakeFixPlanRepo : IPerformanceFixPlanRepository
{
    public readonly List<FixPlanRow> Plans = new();
    public readonly List<FixPlanItemRow> Items = new();
    public readonly List<FixHistoryRow> History = new();
    public readonly List<FixComparisonRow> Comparisons = new();
    public readonly HashSet<Guid> Members = new();

    public Task CreatePlanAsync(FixPlanRow plan, IReadOnlyList<FixPlanItemRow> items, IReadOnlyList<FixHistoryRow> history, CancellationToken ct = default)
    {
        Plans.Add(plan);
        Items.AddRange(items);
        History.AddRange(history);
        return Task.CompletedTask;
    }

    public Task<FixPlanRow?> GetPlanAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct = default) =>
        Task.FromResult(Plans.FirstOrDefault(p => p.Id == planId && p.OrganizationId == organizationId && p.WebsiteId == websiteId));

    public Task<(IReadOnlyList<FixPlanListRow> Items, long Total)> ListPlansAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, string? status, int offset, int take, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<FixPlanListRow>, long)>((new List<FixPlanListRow>(), 0));

    public Task UpdatePlanAsync(FixPlanRow plan, IReadOnlyList<FixHistoryRow> history, CancellationToken ct = default)
    {
        History.AddRange(history);
        return Task.CompletedTask;
    }

    // Reads return copies (like a SQL store), so a service mutating an item cannot change the stored row without going through the repository.
    private static FixPlanItemRow Copy(FixPlanItemRow i) => new()
    {
        Id = i.Id, OrganizationId = i.OrganizationId, PlanId = i.PlanId, RecommendationId = i.RecommendationId, Title = i.Title, Description = i.Description, MetricCode = i.MetricCode, Priority = i.Priority,
        Effort = i.Effort, Instructions = i.Instructions, AssignedUserId = i.AssignedUserId, Status = i.Status, StartedAt = i.StartedAt, CompletedAt = i.CompletedAt, Notes = i.Notes, CreatedAt = i.CreatedAt, UpdatedAt = i.UpdatedAt
    };

    public Task<IReadOnlyList<FixPlanItemRow>> ListItemsAsync(Guid organizationId, Guid planId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FixPlanItemRow>>(Items.Where(i => i.OrganizationId == organizationId && i.PlanId == planId).Select(Copy).ToList());

    public Task<FixPlanItemRow?> GetItemAsync(Guid organizationId, Guid planId, Guid itemId, CancellationToken ct = default) =>
        Task.FromResult(Items.Where(i => i.Id == itemId && i.OrganizationId == organizationId && i.PlanId == planId).Select(Copy).FirstOrDefault());

    public Task<bool> TryAddItemAsync(FixPlanItemRow item, FixHistoryRow history, CancellationToken ct = default)
    {
        if (item.RecommendationId is not null && Items.Any(i => i.PlanId == item.PlanId && i.RecommendationId == item.RecommendationId)) return Task.FromResult(false);
        Items.Add(Copy(item));
        History.Add(history);
        return Task.FromResult(true);
    }

    public Task UpdateItemAsync(FixPlanItemRow item, FixHistoryRow history, CancellationToken ct = default)
    {
        Items[Items.FindIndex(i => i.Id == item.Id)] = Copy(item);
        History.Add(history);
        return Task.CompletedTask;
    }

    public Task<bool> TryChangeItemStatusAsync(FixPlanItemRow item, string expectedStatus, FixHistoryRow history, CancellationToken ct = default)
    {
        var index = Items.FindIndex(i => i.Id == item.Id);
        if (Items[index].Status != expectedStatus) return Task.FromResult(false); // someone else moved it first
        Items[index] = Copy(item);
        History.Add(history);
        return Task.FromResult(true);
    }

    public Task<(IReadOnlyList<FixHistoryRow> Items, long Total)> ListPlanHistoryAsync(Guid organizationId, Guid planId, int offset, int take, CancellationToken ct = default)
    {
        var rows = History.Where(h => h.OrganizationId == organizationId && h.PlanId == planId).OrderByDescending(h => h.ChangedAt).ToList();
        return Task.FromResult<(IReadOnlyList<FixHistoryRow>, long)>((rows.Skip(offset).Take(take).ToList(), rows.Count));
    }

    public Task<IReadOnlyList<FixHistoryRow>> ListPageHistoryAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FixHistoryRow>>(History.Where(h => h.OrganizationId == organizationId && h.WebsiteId == websiteId && h.CrawlPageId == crawlPageId).Take(take).ToList());

    public Task<bool> TryAddHistoryAsync(FixHistoryRow row, CancellationToken ct = default)
    {
        if (row.DedupeKey is not null && History.Any(h => h.DedupeKey == row.DedupeKey)) return Task.FromResult(false);
        History.Add(row);
        return Task.FromResult(true);
    }

    public Task<int> AddComparisonsAsync(IReadOnlyList<FixComparisonRow> rows, CancellationToken ct = default)
    {
        var added = 0;
        foreach (var r in rows)
        {
            if (Comparisons.Any(c => c.BaselineAuditId == r.BaselineAuditId && c.ReauditId == r.ReauditId && c.CrawlPageId == r.CrawlPageId && c.Device == r.Device && c.MeasurementType == r.MeasurementType && c.MetricCode == r.MetricCode)) continue;
            Comparisons.Add(r);
            added++;
        }
        return Task.FromResult(added);
    }

    public Task<IReadOnlyList<FixComparisonRow>> ListComparisonsAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, Guid? baselineAuditId, Guid? reauditId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FixComparisonRow>>(Comparisons.Where(c => c.OrganizationId == organizationId && c.WebsiteId == websiteId && c.CrawlPageId == crawlPageId
            && (baselineAuditId is null || c.BaselineAuditId == baselineAuditId) && (reauditId is null || c.ReauditId == reauditId)).Take(take).ToList());

    public Task<bool> IsOrganizationMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => Task.FromResult(Members.Contains(userId));
}
