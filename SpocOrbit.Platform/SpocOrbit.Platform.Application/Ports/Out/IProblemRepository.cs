using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Read-only, cross-table (seo_findings + a11y_findings) queries for the Problem Dashboard
/// (DG-PROB-001 / BE-PROB-001). Deliberately reuses the existing Findings tables rather than a new one.</summary>
public interface IProblemRepository
{
    /// <summary>Filtered, sorted, paginated rows plus the matching count capped at <paramref name="countCap"/> + 1
    /// (the extra row tells the caller the real total is larger). Archived websites are excluded unless named.</summary>
    Task<(IReadOnlyList<ProblemRow> Items, long TotalCount)> ListAsync(
        Guid organizationId, ProblemFilters filters, PageRequest page, int countCap, CancellationToken ct = default);

    Task<ProblemSummaryRow> GetSummaryAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default);

    /// <summary>Counts for GET problems/summary, honouring the list filters (the default Resolved exclusion is not
    /// applied here — the service derives "current" from the groups).</summary>
    Task<ProblemOverviewRows> GetOverviewAsync(Guid organizationId, ProblemFilters filters, CancellationToken ct = default);

    Task<ProblemDetailRow?> GetDetailAsync(Guid organizationId, ProblemSource source, Guid findingId, CancellationToken ct = default);

    /// <summary>The website's last classified crawls and whether this fingerprint was found in each.</summary>
    Task<IReadOnlyList<ProblemHistoryRow>> GetHistoryAsync(Guid organizationId, Guid websiteId, ProblemSource source,
        string fingerprint, int take, CancellationToken ct = default);

    /// <summary>Distinct rule codes present on the organization's findings (for the filter options).</summary>
    Task<IReadOnlyList<ProblemRuleCodeRow>> ListRuleCodesAsync(Guid organizationId, CancellationToken ct = default);
}
