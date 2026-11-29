using SpocOrbit.Platform.Application.Models.Monitoring;

namespace SpocOrbit.Platform.Application.Ports.Out;

public interface ICrawlComparisonRepository
{
    /// <summary>Reads the fingerprints a crawl job actually found, straight from seo_findings/
    /// a11y_findings, filtered to rows this job touched. Only safe to call once, right after that
    /// job's own scanning finishes and before any later job could touch the same website (single
    /// active job per website — enforced by the crawl scheduler) — see V015 migration comment for
    /// why this can't be reconstructed reliably after the fact.</summary>
    Task<IReadOnlyList<CurrentFindingRow>> GetCurrentFindingsAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, CancellationToken ct = default);

    /// <summary>The most recent *usable* comparison for this website — one with a stored comparison
    /// row, excluding the job currently being compared. Null if none exists yet (this crawl becomes
    /// the new baseline).</summary>
    Task<ComparisonSummaryRow?> GetPreviousComparisonAsync(Guid organizationId, Guid websiteId,
        Guid excludeCrawlJobId, CancellationToken ct = default);

    /// <summary>The non-Resolved items from a comparison — "what that job found", used as the
    /// "previous" set for the next comparison.</summary>
    Task<IReadOnlyList<ComparisonItemRow>> GetActiveItemsAsync(Guid comparisonId, CancellationToken ct = default);

    /// <summary>Persists a comparison and its items in one transaction. Upserts by crawl_job_id —
    /// re-running comparison for the same job replaces its previous result rather than duplicating.</summary>
    Task<ComparisonSummaryRow> SaveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
        Guid? previousCrawlJobId, bool isBaseline, IReadOnlyList<ComparisonItemRow> items, CancellationToken ct = default);

    /// <summary>BE-PROB-001: for previously-current findings absent from this crawl, whether their page was checked
    /// again (SEO: fetched OK; Accessibility: a11y_status = Scanned) and how many crawls they have gone unchecked.</summary>
    Task<IReadOnlyList<AbsentFindingStateRow>> GetAbsentFindingStatesAsync(Guid organizationId, Guid websiteId,
        Guid crawlJobId, IReadOnlyList<ComparisonItemRow> absent, CancellationToken ct = default);

    /// <summary>BE-PROB-001: copies a saved comparison's classification onto the findings rows (change_status,
    /// is_current, consecutive_crawls), retires rows that left the current set and moves the website's
    /// "latest classified" pointer — one locked transaction, skipped when a newer job was already classified,
    /// identical on re-run.</summary>
    Task ApplyProblemStateAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid comparisonId,
        CancellationToken ct = default);

    Task<ComparisonSummaryRow?> GetLatestAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<IReadOnlyList<ComparisonSummaryRow>> ListHistoryAsync(Guid organizationId, Guid websiteId,
        int limit, CancellationToken ct = default);

    Task<ComparisonSummaryRow?> GetByIdAsync(Guid organizationId, Guid comparisonId, CancellationToken ct = default);

    Task<IReadOnlyList<ComparisonItemRow>> GetItemsAsync(Guid comparisonId, string? classification, CancellationToken ct = default);
}
