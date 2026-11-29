using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface ISeoFindingRepository
{
    /// <summary>Upserts a finding by (website, fingerprint): inserts new, or refreshes last_seen on repeat.</summary>
    Task UpsertAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, string ruleCode, int category,
        int severity, string url, string? evidence, string description, string fingerprint, CancellationToken ct = default);

    Task<IReadOnlyList<SeoFindingRow>> ListAsync(Guid organizationId, Guid websiteId,
        SeoCategory? category, SeoSeverity? severity, FindingStatus? status, CancellationToken ct = default);

    // ---- DG-ON-001-BE overview reads. "Current" = Open and (is_current = 1 OR change_status IS NULL), the Problems convention. ----

    /// <summary>Current-finding counts grouped by severity.</summary>
    Task<IReadOnlyList<SeoSeverityCountRow>> GetCurrentSeverityCountsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Rules with the most distinct affected URLs among current findings.</summary>
    Task<IReadOnlyList<SeoTopRuleRow>> GetTopRulesAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    /// <summary>URLs with the most current findings.</summary>
    Task<IReadOnlyList<SeoTopPageRow>> GetTopPagesAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    /// <summary>Most recently seen current findings.</summary>
    Task<IReadOnlyList<SeoFindingRow>> ListRecentCurrentAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    /// <summary>Fetches a single finding for the tenant/website, or null if it doesn't exist/belong to them.</summary>
    Task<SeoFindingRow?> GetByIdAsync(Guid organizationId, Guid websiteId, Guid findingId, CancellationToken ct = default);

    /// <summary>Updates a finding's status (e.g. user marks it Resolved/Ignored after applying the suggested fix).
    /// Returns the updated row, or null if no matching finding exists for this tenant/website.</summary>
    Task<SeoFindingRow?> UpdateStatusAsync(Guid organizationId, Guid websiteId, Guid findingId,
        FindingStatus status, CancellationToken ct = default);
}
