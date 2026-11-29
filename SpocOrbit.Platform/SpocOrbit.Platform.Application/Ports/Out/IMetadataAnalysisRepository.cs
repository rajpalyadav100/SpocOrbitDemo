using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Metadata;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-005: persistence for Metadata and Heading analysis. Reads page facts through <c>crawl_jobs</c> (tenant + website + audit filter),
/// stores one immutable snapshot per run in <c>seo_metadata_evaluations</c>, and reuses <c>seo_findings</c> for findings.
/// </summary>
public interface IMetadataAnalysisRepository
{
    /// <summary>Pages of an audit with their facts. <paramref name="includeJson"/> false skips the heading/social JSON (list views).
    /// Deterministic order (url, id), capped at <paramref name="max"/>.</summary>
    Task<IReadOnlyList<MetadataPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, bool includeJson,
        CancellationToken ct = default);

    /// <summary>Keyset-paged read used by the export so the whole audit is never held in memory. Pass null cursors for the first batch.</summary>
    Task<IReadOnlyList<MetadataPageRow>> LoadPageBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string? afterUrl, Guid? afterId,
        int take, CancellationToken ct = default);

    Task<IReadOnlyList<MetadataPageRow>> LoadPagesByIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid> pageIds,
        CancellationToken ct = default);

    /// <summary>Pages of the audit whose extraction Completed.</summary>
    Task<int> CountExtractedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Queues a run unless one is already Pending/Running for the audit; returns that run's id and whether this call created it.</summary>
    Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
        CancellationToken ct = default);

    /// <summary>Atomically claims one Pending run (or a Running one whose lease expired). Null when there is nothing to do.</summary>
    Task<MetadataWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default);

    Task CompleteAsync(Guid evaluationId, string status, int pagesAnalyzed, int metadataIssues, int headingIssues, string resultsJson,
        DateTimeOffset completedAt, CancellationToken ct = default);

    Task FailAsync(Guid evaluationId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default);

    /// <summary>Newest Completed/CompletedWithErrors run of the audit.</summary>
    Task<MetadataEvaluationRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>The Pending/Running run of the audit, if any (no result JSON).</summary>
    Task<MetadataEvaluationRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Latest completed run per audit, newest first (summary changes and issue history).</summary>
    Task<IReadOnlyList<MetadataEvaluationRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    /// <summary>Same MERGE contract as the technical engine: unique (website_id, fingerprint); a recurring finding is updated, never duplicated.</summary>
    Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity,
        string url, string? evidence, string description, string fingerprint, CancellationToken ct = default);

    /// <summary>First/last seen per META/HEAD rule across the website's findings.</summary>
    Task<IReadOnlyList<MetadataFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>GAP-24: finding counts and the unified status of each META/HEAD rule on the website.</summary>
    Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
}
