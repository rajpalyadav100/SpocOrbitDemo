using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Seo.Links;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-007: persistence for Link and Image analysis. Link and image rows live in <c>seo_page_links</c> / <c>seo_page_images</c> (every row carries
/// organization, website, crawl job and crawl page); crawl pages and page facts have no tenant column of their own, so every read is joined to
/// <c>crawl_jobs</c> and filtered by organization, website and audit. Runs (queue and immutable snapshot) live in <c>seo_link_image_runs</c>; issues reuse
/// <c>seo_findings</c>. Nothing here deletes historical audit data.
/// </summary>
public interface ILinksImagesRepository
{
    /// <summary>Pages of the audit whose extraction Completed (their links and images are stored in the page facts).</summary>
    Task<int> CountPagesWithFactsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    // ---- run queue ----

    /// <summary>Queues a run unless one is already Pending/Running for the audit; returns that run's id and whether this call created it.</summary>
    Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
        CancellationToken ct = default);

    /// <summary>Atomically claims one Pending run (or a Running one whose lease expired). Null when there is nothing to do.</summary>
    Task<LinksImagesWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default);

    /// <summary>Persists progress and renews the run's lease.</summary>
    Task UpdateProgressAsync(Guid runId, string phase, int linksTotal, int linksChecked, int imagesTotal, int imagesChecked, DateTimeOffset now,
        CancellationToken ct = default);

    Task CompleteAsync(Guid runId, string status, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default);

    Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default);

    Task<LinksImagesRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    Task<LinksImagesRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Latest completed run per audit, newest first (issue history).</summary>
    Task<IReadOnlyList<LinksImagesRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    // ---- extraction and validation ----

    /// <summary>Crawl pages of the audit with status, discovery source, redirect chain and canonical URL. Deterministic order, capped at <paramref name="max"/>.</summary>
    Task<IReadOnlyList<LinkPage>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default);

    /// <summary>Keyset-paged (by page id) stored link/image JSON of pages whose extraction Completed. Pass null for the first batch.</summary>
    Task<IReadOnlyList<LinksImagesFactsRow>> LoadFactsBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? afterPageId, int take,
        CancellationToken ct = default);

    /// <summary>Inserts occurrences that do not exist yet (unique per crawl job and occurrence hash). Re-running never duplicates a row.</summary>
    Task InsertLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesLinkInsert> rows, DateTimeOffset now,
        CancellationToken ct = default);

    Task InsertImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesImageInsert> rows, DateTimeOffset now,
        CancellationToken ct = default);

    /// <summary>Distinct normalized targets of internal links not validated yet (NotChecked), capped.</summary>
    Task<IReadOnlyList<string>> ListUncheckedLinkTargetsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take, CancellationToken ct = default);

    /// <summary>Distinct normalized targets of EXTERNAL links not validated yet (NotChecked), capped. Defaults to none so test fakes need not implement it.</summary>
    Task<IReadOnlyList<string>> ListUncheckedExternalLinkTargetsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

    /// <summary>Stores the validation results of external link targets. Defaults to a no-op.</summary>
    Task SaveExternalLinkChecksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesLinkCheckSave> results, CancellationToken ct = default) => Task.CompletedTask;

    Task<IReadOnlyList<string>> ListUncheckedImageUrlsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int take, CancellationToken ct = default);

    Task SaveLinkChecksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesLinkCheckSave> results, CancellationToken ct = default);

    Task SaveImageChecksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<LinksImagesImageCheckSave> results, CancellationToken ct = default);

    /// <summary>Counts for run progress: total link/image occurrences and how many were validated or intentionally skipped.</summary>
    Task<(int LinksTotal, int LinksChecked, int ImagesTotal, int ImagesChecked)> CountProgressAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        CancellationToken ct = default);

    // ---- evaluation ----

    Task<IReadOnlyList<LinkRecord>> LoadLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default);

    Task<IReadOnlyList<ImageRecord>> LoadImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default);

    /// <summary>Same MERGE contract as the other analysis engines: unique (website_id, fingerprint); a recurring finding is updated, never duplicated.</summary>
    Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity, string url,
        string? evidence, string description, string fingerprint, CancellationToken ct = default);

    /// <summary>First/last seen per LINK and IMG rule across the website's findings.</summary>
    Task<IReadOnlyList<LinksImagesFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Persisted finding counts per LINK and IMG rule by status.</summary>
    Task<IReadOnlyList<LinksImagesRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Sets Open (0) or Ignored (2) on the website's non-Resolved findings of one rule. Returns the number of rows changed.</summary>
    Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default);

    // ---- listings (server-side filtering, sorting and paging) ----

    Task<PagedResult<LinksImagesLinkRow>> ListLinksAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesLinkFilter filter, int offset, int take,
        CancellationToken ct = default);

    /// <summary>Keyset batch (ordered by id) of the filtered links for the export.</summary>
    Task<IReadOnlyList<LinksImagesLinkRow>> ExportLinksBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesLinkFilter filter,
        Guid? afterId, int take, CancellationToken ct = default);

    Task<PagedResult<LinksImagesImageRow>> ListImagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesImageFilter filter, long largeImageBytes,
        int offset, int take, CancellationToken ct = default);

    Task<IReadOnlyList<LinksImagesImageRow>> ExportImagesBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, LinksImagesImageFilter filter,
        long largeImageBytes, Guid? afterId, int take, CancellationToken ct = default);
}
