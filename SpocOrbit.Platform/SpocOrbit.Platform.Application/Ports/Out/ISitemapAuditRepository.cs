using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Seo.Sitemap;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-ON-008: persistence for sitemap audits. Sitemap files live in <c>seo_sitemap_audits</c> and their URLs in <c>seo_sitemap_urls</c> (V036, unique per crawl job
/// and URL hash, so a retried or repeated run updates rows instead of duplicating them); runs (queue and immutable snapshot) live in <c>seo_sitemap_runs</c>;
/// issues reuse <c>seo_findings</c>. Crawl pages and page facts have no tenant column of their own, so every read is joined to <c>crawl_jobs</c> and filtered by
/// organization, website and audit. Nothing here deletes historical audit data.
/// </summary>
public interface ISitemapAuditRepository
{
    // ---- run queue ----

    /// <summary>Queues a run unless one is already Pending/Running for the audit; returns that run's id and whether this call created it.</summary>
    Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
        CancellationToken ct = default);

    /// <summary>Atomically claims one Pending run (or a Running one whose lease expired). Null when there is nothing to do.</summary>
    Task<SitemapWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default);

    /// <summary>Persists progress and renews the run's lease.</summary>
    Task UpdateProgressAsync(Guid runId, string phase, int sitemapCount, DateTimeOffset now, CancellationToken ct = default);

    Task CompleteAsync(Guid runId, string status, int sitemapCount, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default);

    Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default);

    Task<SitemapRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    Task<SitemapRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    // ---- processing ----

    /// <summary>Crawl pages of the audit with status, final URL, canonical and robots directives. Deterministic order, capped at <paramref name="max"/>.</summary>
    Task<IReadOnlyList<SitemapCrawlPage>> LoadCrawlPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default);

    /// <summary>Inserts or updates the sitemap file (unique per crawl job and URL hash) and returns its id.</summary>
    Task<Guid> UpsertAuditAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapAuditSave audit, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Inserts or updates URL rows of one sitemap (unique per sitemap and URL hash). Re-running never duplicates a row.</summary>
    Task UpsertUrlsAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, IReadOnlyList<SitemapUrlSave> rows, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Same MERGE contract as the other analysis engines: unique (website_id, fingerprint); a recurring finding is updated, never duplicated.</summary>
    Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity, string url,
        string? evidence, string description, string fingerprint, CancellationToken ct = default);

    // ---- reads ----

    Task<IReadOnlyList<SitemapFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>GAP-24: finding counts and the unified status of each SM rule on the website.</summary>
    Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<SitemapTotalsRow> GetTotalsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    Task<PagedResult<SitemapAuditRow>> ListAuditsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, SitemapListFilter filter, int offset, int take,
        CancellationToken ct = default);

    Task<SitemapAuditRow?> GetAuditAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, CancellationToken ct = default);

    /// <summary>Design gap 7: inserts or replaces the stored source of one sitemap file (keyed by the sitemap file id).</summary>
    Task SaveSourceAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, string content, bool truncated, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Design gap 7: the stored source of one sitemap file, tenant- and website-filtered; null when none was stored.</summary>
    Task<SitemapSourceRow?> GetSourceAsync(Guid organizationId, Guid websiteId, Guid sitemapAuditId, CancellationToken ct = default);

    Task<PagedResult<SitemapUrlRow>> ListUrlsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid sitemapId, SitemapUrlFilter filter, int offset, int take,
        CancellationToken ct = default);
}
