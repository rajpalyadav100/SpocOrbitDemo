using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Content;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-006: persistence for Content Quality analysis. Reads page facts through <c>crawl_jobs</c> (tenant + website + audit filter), stores one
/// immutable snapshot per run in <c>seo_content_analysis_runs</c>, per-page metrics in <c>seo_page_content_analysis</c>, and reuses <c>seo_findings</c>.
/// </summary>
public interface IContentAnalysisRepository
{
    /// <summary>Pages of an audit with their facts. <paramref name="includeText"/> false skips the main text and JSON (list views).
    /// Deterministic order (url, id), capped at <paramref name="max"/>.</summary>
    Task<IReadOnlyList<ContentPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, bool includeText,
        CancellationToken ct = default);

    /// <summary>Keyset-paged read used by the export so the whole audit is never held in memory. Pass null cursors for the first batch.</summary>
    Task<IReadOnlyList<ContentPageRow>> LoadPageBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string? afterUrl, Guid? afterId,
        int take, CancellationToken ct = default);

    Task<IReadOnlyList<ContentPageRow>> LoadPagesByIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid> pageIds,
        bool includeText, CancellationToken ct = default);

    /// <summary>Pages of the audit whose extraction Completed with main content captured (extractor 1.1.0+).</summary>
    Task<int> CountPagesWithMainContentAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Queues a run unless one is already Pending/Running for the audit; returns that run's id and whether this call created it.</summary>
    Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
        CancellationToken ct = default);

    /// <summary>Atomically claims one Pending run (or a Running one whose lease expired). Null when there is nothing to do.</summary>
    Task<ContentWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default);

    Task CompleteAsync(Guid runId, string status, int pagesAnalyzed, int issueCount, string resultsJson, DateTimeOffset completedAt,
        CancellationToken ct = default);

    Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default);

    /// <summary>Newest Completed/CompletedWithErrors run of the audit.</summary>
    Task<ContentRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>The Pending/Running run of the audit, if any (no result JSON).</summary>
    Task<ContentRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Latest completed run per audit, newest first (summary changes and issue history).</summary>
    Task<IReadOnlyList<ContentRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    /// <summary>Same MERGE contract as the metadata engine: unique (website_id, fingerprint); a recurring finding is updated, never duplicated.</summary>
    Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity,
        string url, string? evidence, string description, string fingerprint, CancellationToken ct = default);

    /// <summary>Idempotent upsert of per-page metrics, unique per (crawl_page_id, analysis_version): reprocessing an audit never duplicates rows.</summary>
    Task UpsertPageAnalysesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string analysisVersion, IReadOnlyList<ContentPageAnalysisRow> rows,
        DateTimeOffset now, CancellationToken ct = default);

    /// <summary>First/last seen per CONTENT rule across the website's findings.</summary>
    Task<IReadOnlyList<ContentFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Persisted finding counts per CONTENT rule by status, with the GAP-18 unified status (GAP-34: the shared on-page row).</summary>
    Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Sets Open (0) or Ignored (2) on the website's non-Resolved findings of one CONTENT rule. Returns the number of rows changed.</summary>
    Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default);
}
