using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.StructuredData;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// BE-ON-009: persistence for Structured Data analysis. Entities live in <c>SEO_StructuredData</c> (every row carries organization, website, crawl job and crawl
/// page); crawl pages and page facts have no tenant column, so those reads are joined to <c>crawl_jobs</c> and filtered by organization, website and audit.
/// Runs (queue, retry counter and immutable snapshot) live in <c>seo_structured_data_runs</c>; issues reuse <c>seo_findings</c>. Nothing here deletes history.
/// </summary>
public interface IStructuredDataRepository
{
    /// <summary>Pages of the audit whose extraction Completed (their structured data is stored in the page facts).</summary>
    Task<int> CountPagesWithFactsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    // ---- run queue ----
    Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string validatorVersion, string ruleSetVersion,
        CancellationToken ct = default);

    /// <summary>Atomically claims one Pending run (or a Running one whose lease expired) and increments its attempt counter.</summary>
    Task<StructuredDataWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default);

    Task UpdateProgressAsync(Guid runId, string phase, int pagesTotal, int pagesProcessed, int pagesFailed, int entityCount, DateTimeOffset now, CancellationToken ct = default);

    Task CompleteAsync(Guid runId, string status, int issueCount, string resultsJson, DateTimeOffset completedAt, CancellationToken ct = default);

    /// <summary>Marks a transient failure: back to Pending for another attempt.</summary>
    Task RequeueAsync(Guid runId, string errorCode, CancellationToken ct = default);

    Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default);

    Task<StructuredDataRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);
    Task<StructuredDataRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);
    Task<IReadOnlyList<StructuredDataRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);

    // ---- processing ----
    Task<IReadOnlyList<StructuredDataFactsRow>> LoadFactsBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? afterPageId, int take, CancellationToken ct = default);

    /// <summary>Upserts the entities of one page by (crawl_page_id, entity_key): reprocessing never duplicates a row. Returns the generated/existing ids by entity key.</summary>
    Task<IReadOnlyDictionary<string, Guid>> UpsertEntitiesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<StructuredDataEntityUpsert> rows,
        DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Same MERGE contract as the other analysis engines: unique (website_id, fingerprint); a recurring finding is updated, never duplicated.</summary>
    Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity, string url,
        string? evidence, string description, string fingerprint, CancellationToken ct = default);

    Task<IReadOnlyList<StructuredDataFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<IReadOnlyList<StructuredDataRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Sets Open (0) or Ignored (2) on the website's non-Resolved findings of one rule. Returns the number of rows changed.</summary>
    Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default);

    // ---- reads (server-side filtering, sorting and paging) ----
    Task<StructuredDataSummaryRow> GetSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);
    Task<IReadOnlyList<StructuredDataCountRow>> ListSchemaTypeCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);
    Task<IReadOnlyList<StructuredDataCountRow>> ListSourceCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    Task<PagedResult<StructuredDataPageRow>> ListPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, StructuredDataPageFilter filter, int offset, int take,
        CancellationToken ct = default);

    Task<PagedResult<StructuredDataEntityRow>> ListEntitiesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, StructuredDataEntityFilter filter, int offset, int take,
        CancellationToken ct = default);

    Task<StructuredDataEntityRow?> GetEntityAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid entityId, CancellationToken ct = default);
}
