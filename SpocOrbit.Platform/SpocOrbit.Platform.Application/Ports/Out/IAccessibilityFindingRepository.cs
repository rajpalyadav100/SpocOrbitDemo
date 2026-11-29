using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Tenant-scoped persistence for accessibility findings (DG-A11Y-001 / BE-A11Y-001).</summary>
public interface IAccessibilityFindingRepository
{
    /// <summary>Insert-or-update by (website, fingerprint): a recurring finding updates in place
    /// and re-opens if it had been marked Resolved; a resolved/ignored finding that isn't seen again
    /// simply stops being touched (still visible in history until the user acts on it).</summary>
    Task UpsertAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, A11yFindingDraft draft, CancellationToken ct = default);

    /// <summary>Retry safety: removes findings this crawl job already wrote for <paramref name="url"/> whose
    /// fingerprint the latest run did not produce. Findings from earlier jobs are never touched.</summary>
    Task DeleteStaleForPageAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string url,
        IReadOnlyCollection<string> keepFingerprints, CancellationToken ct = default);

    Task<(IReadOnlyList<A11yFindingRow> Items, long TotalCount)> ListPagedAsync(Guid organizationId, Guid websiteId,
        A11yFindingFilter filter, PageRequest page, CancellationToken ct = default);

    /// <summary>Severity / manual-review totals for the list header (not affected by list filters or paging).</summary>
    Task<A11yFindingSummary> GetCountsAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default);

    Task<A11yFindingRow?> GetByIdAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default);

    /// <summary>Same as <see cref="GetByIdAsync"/> plus the structured evidence (<c>EvidenceJson</c>).</summary>
    Task<A11yFindingRow?> GetDetailAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default);

    Task<IReadOnlyList<A11ySummaryGroupRow>> GetSummaryGroupsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        CancellationToken ct = default);

    Task<IReadOnlyList<A11yTopRuleRow>> GetTopRulesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take,
        CancellationToken ct = default);

    /// <summary>Updates a finding's status (e.g. user fixed the issue or marked it a false positive).
    /// Returns the updated row, or null if no matching finding exists for this tenant/website.</summary>
    Task<A11yFindingRow?> UpdateStatusAsync(Guid organizationId, Guid websiteId, Guid findingId,
        FindingStatus status, CancellationToken ct = default);
}

/// <summary>BE-A11Y-001: per-page accessibility scan status on <c>crawl_pages</c>. Kept separate from
/// <see cref="ICrawlPageRepository"/> so the crawl module's contract is unchanged. Reads join through
/// <c>crawl_jobs</c> to enforce the organization filter.</summary>
public interface IAccessibilityPageRepository
{
    Task SetScanResultAsync(Guid crawlPageId, string status, int? durationMs, int? violationCount, int? incompleteCount,
        string? errorCode, string? axeVersion, DateTimeOffset? scannedAt, CancellationToken ct = default);

    Task<(IReadOnlyList<A11yPageRow> Items, long TotalCount)> ListAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        string? status, PageRequest page, CancellationToken ct = default);

    Task<IReadOnlyList<A11yPageStatusCountRow>> GetStatusCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        CancellationToken ct = default);

    Task<A11yScanMetaRow?> GetScanMetaAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);
}
