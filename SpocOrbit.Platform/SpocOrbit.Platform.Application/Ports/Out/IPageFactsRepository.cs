using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Extraction;
using SpocOrbit.Platform.Application.Models.PageFacts;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-003: persistence for <c>dbo.SEO_PageFacts</c>. The table has no organization_id; every read joins
/// <c>crawl_pages</c> and <c>crawl_jobs</c> and filters organization + website there (tenant isolation, Golden Rule 2).
/// </summary>
public interface IPageFactsRepository
{
    /// <summary>Insert-or-update the single row of a crawl page (unique crawl_page_id; idempotent, race-safe).</summary>
    Task UpsertAsync(Guid crawlPageId, ExtractedPageFacts facts, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Queues Pending rows: missing rows for fetched pages (unless <paramref name="retryFailedOnly"/>) and Failed rows
    /// back to Pending. Returns (fetched pages in the job, pages now Pending).</summary>
    Task<(int TotalPages, int EligiblePages)> EnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        bool retryFailedOnly, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>Number of Pending rows of the job (an active extraction).</summary>
    Task<int> CountPendingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    /// <summary>Atomically claims up to <paramref name="batchSize"/> Pending rows (UPDLOCK, READPAST). A claim older than
    /// <paramref name="leaseCutoff"/> is considered abandoned and may be re-claimed (worker crash recovery).</summary>
    Task<IReadOnlyList<PageFactsWorkItem>> ClaimPendingAsync(int batchSize, DateTimeOffset now, DateTimeOffset leaseCutoff,
        CancellationToken ct = default);

    Task<PageFactsCountsRow> GetCountsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    Task<(PageFactsOverviewRow Counts, IReadOnlyList<PageFactsLanguageRow> Languages)> GetOverviewAsync(Guid organizationId,
        Guid websiteId, Guid crawlJobId, CancellationToken ct = default);

    Task<(IReadOnlyList<PageFactListRow> Items, long TotalCount)> ListAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        PageFactListFilter filter, PageRequest page, CancellationToken ct = default);

    Task<PageFactDetailRow?> GetAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid crawlPageId, CancellationToken ct = default);

    /// <summary><paramref name="type"/> must be one of <see cref="PageFactElementTypes.All"/>.</summary>
    Task<(IReadOnlyList<PageFactElementRow> Items, long TotalCount)> ListElementsAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, string type, string? search, PageRequest page, CancellationToken ct = default);
}
