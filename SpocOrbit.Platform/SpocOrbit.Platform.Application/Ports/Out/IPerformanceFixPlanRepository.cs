using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-012 Flow 2: persistence for page-wise fix plans, checklist items, history and comparisons. Every query filters <c>organization_id</c>. Multi-row writes (a plan with its items and
/// history, an item change with its history) run in one transaction. History and comparisons are append-only: there is no update or delete path for them.
/// </summary>
public interface IPerformanceFixPlanRepository
{
    // ---- plans ----
    /// <summary>Creates the plan, its items and the history rows atomically.</summary>
    Task CreatePlanAsync(FixPlanRow plan, IReadOnlyList<FixPlanItemRow> items, IReadOnlyList<FixHistoryRow> history, CancellationToken ct = default);

    Task<FixPlanRow?> GetPlanAsync(Guid organizationId, Guid websiteId, Guid planId, CancellationToken ct = default);

    /// <summary>Plans newest first with their item counters, optionally for one page and/or status.</summary>
    Task<(IReadOnlyList<FixPlanListRow> Items, long Total)> ListPlansAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, string? status, int offset, int take, CancellationToken ct = default);

    /// <summary>Updates the editable plan fields and records the history rows atomically.</summary>
    Task UpdatePlanAsync(FixPlanRow plan, IReadOnlyList<FixHistoryRow> history, CancellationToken ct = default);

    // ---- items ----
    Task<IReadOnlyList<FixPlanItemRow>> ListItemsAsync(Guid organizationId, Guid planId, CancellationToken ct = default);
    Task<FixPlanItemRow?> GetItemAsync(Guid organizationId, Guid planId, Guid itemId, CancellationToken ct = default);

    /// <summary>Adds the item and its history row atomically. False when the recommendation is already on the plan (unique per plan and recommendation).</summary>
    Task<bool> TryAddItemAsync(FixPlanItemRow item, FixHistoryRow history, CancellationToken ct = default);

    /// <summary>Updates the editable item fields and records the history row atomically.</summary>
    Task UpdateItemAsync(FixPlanItemRow item, FixHistoryRow history, CancellationToken ct = default);

    /// <summary>Moves the item to its new status and records the history row atomically, only while the item still has <paramref name="expectedStatus"/> (false when it changed meanwhile).</summary>
    Task<bool> TryChangeItemStatusAsync(FixPlanItemRow item, string expectedStatus, FixHistoryRow history, CancellationToken ct = default);

    // ---- history ----
    Task<(IReadOnlyList<FixHistoryRow> Items, long Total)> ListPlanHistoryAsync(Guid organizationId, Guid planId, int offset, int take, CancellationToken ct = default);
    Task<IReadOnlyList<FixHistoryRow>> ListPageHistoryAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, int take, CancellationToken ct = default);

    /// <summary>Appends a history row unless one with the same dedupe key exists. True when a row was written.</summary>
    Task<bool> TryAddHistoryAsync(FixHistoryRow row, CancellationToken ct = default);

    // ---- comparisons ----
    /// <summary>Inserts the comparison rows that do not exist yet for their audit pair, page, device, type and metric. Existing rows are never changed. Returns how many were inserted.</summary>
    Task<int> AddComparisonsAsync(IReadOnlyList<FixComparisonRow> rows, CancellationToken ct = default);

    /// <summary>Stored comparison rows of one page, newest first, optionally for one baseline/re-audit pair.</summary>
    Task<IReadOnlyList<FixComparisonRow>> ListComparisonsAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, Guid? baselineAuditId, Guid? reauditId, int take, CancellationToken ct = default);

    // ---- membership ----
    /// <summary>Whether the user belongs to the organization (assignee check).</summary>
    Task<bool> IsOrganizationMemberAsync(Guid organizationId, Guid userId, CancellationToken ct = default);
}
