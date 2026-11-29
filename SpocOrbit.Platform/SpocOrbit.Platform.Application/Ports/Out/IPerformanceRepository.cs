using SpocOrbit.Platform.Application.Models.Performance;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// DG-ON-012: persistence for page performance audits, metrics, issues and recommendations. Crawl pages have no tenant column, so page reads join <c>crawl_jobs</c> and
/// filter by organization and website; every other table filters <c>organization_id</c> directly.
/// </summary>
public interface IPerformanceRepository
{
    // ---- eligibility ----
    /// <summary>Id of the website's most recent completed crawl job (null if none).</summary>
    Task<Guid?> GetLatestCompletedCrawlJobIdAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    /// <summary>Crawled HTML pages (fetched, 2xx, with extracted page facts) of a crawl job, optionally limited to the given page ids, in a stable order.</summary>
    Task<IReadOnlyList<PerformancePageRow>> ListEligiblePagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid>? pageIds, int take, CancellationToken ct = default);

    /// <summary>A crawled page of the website (any crawl job) or null when it does not belong to the organization and website.</summary>
    Task<PerformancePageRow?> GetPageAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, CancellationToken ct = default);

    // ---- run queue ----
    /// <summary>Creates an audit with its targets unless the website already has a Pending or Running one (then returns that one with Created = false).</summary>
    Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string scope, string devices, string provider,
        IReadOnlyList<PerformanceTargetInsert> targets, Guid? requestedBy, DateTimeOffset now, CancellationToken ct = default);

    Task<PerformanceWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceTargetRow>> ListPendingTargetsAsync(Guid organizationId, Guid auditId, int take, CancellationToken ct = default);
    Task CompleteTargetAsync(Guid organizationId, Guid targetId, string status, string? errorCode, string? providerVersion, DateTimeOffset? measuredAt, string? diagnosticsJson, int attempts, CancellationToken ct = default);
    Task<PerformanceTargetCounts> CountTargetsAsync(Guid organizationId, Guid auditId, CancellationToken ct = default);
    Task UpdateProgressAsync(Guid auditId, int done, int failed, DateTimeOffset now, CancellationToken ct = default);
    Task CompleteAsync(Guid auditId, string status, int done, int failed, DateTimeOffset completedAt, CancellationToken ct = default);
    Task RequeueAsync(Guid auditId, string errorCode, CancellationToken ct = default);
    Task FailAsync(Guid auditId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default);

    // ---- writes of results (idempotent: unique per audit, page, device and metric / rule) ----
    Task SaveMetricsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<PerformanceMetricInsert> metrics, CancellationToken ct = default);
    Task SaveIssuesAsync(Guid organizationId, Guid websiteId, IReadOnlyList<PerformanceIssueInsert> issues, CancellationToken ct = default);
    /// <summary>Inserts the recommendation unless one with the same fingerprint exists. Returns true when a row was created.</summary>
    Task<bool> TryAddRecommendationAsync(Guid organizationId, PerformanceRecommendationInsert recommendation, DateTimeOffset now, CancellationToken ct = default);
    /// <summary>Stores the AI explanation only if none exists yet (so a retry or race never charges twice). Returns true when this call stored it.</summary>
    Task<bool> TrySetAiExplanationAsync(Guid organizationId, Guid recommendationId, string explanationJson, DateTimeOffset now, CancellationToken ct = default);

    // ---- reads ----
    Task<PerformanceAuditRow?> GetAuditAsync(Guid organizationId, Guid websiteId, Guid auditId, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceAuditRow>> ListAuditsAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);
    Task<PerformanceAuditRow?> GetLatestAuditAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceTargetStatusRow>> ListTargetStatusesAsync(Guid organizationId, Guid auditId, int take, CancellationToken ct = default);
    Task<string?> GetTargetDiagnosticsAsync(Guid organizationId, Guid auditId, Guid crawlPageId, string device, CancellationToken ct = default);

    Task<(IReadOnlyList<PerformancePageListRow> Items, long Total)> ListPagesAsync(Guid organizationId, Guid websiteId, PerformancePageFilter filter, int offset, int take, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceMetricRow>> ListLatestMetricsForPageAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, Guid? auditId, CancellationToken ct = default);
    Task<(IReadOnlyList<PerformanceMetricRow> Items, long Total)> ListMetricHistoryAsync(Guid organizationId, Guid websiteId, Guid crawlPageId, PerformanceMetricFilter filter, int offset, int take, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceMetricSummaryRow>> ListMetricSummaryAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceTrendRow>> ListScoreTrendAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default);
    /// <summary>Core Web Vitals cards: the average of the latest LCP, INP and CLS value per page (or of one audit), per Lab/Field, device and provider. Missing values are not rows.</summary>
    Task<IReadOnlyList<PerformanceCwvCardRow>> ListCwvCardsAsync(Guid organizationId, Guid websiteId, PerformanceCwvFilter filter, CancellationToken ct = default);
    /// <summary>Core Web Vitals trend: the average of LCP, INP and CLS per audit, Lab/Field, device and provider, newest first, limited to <paramref name="take"/> rows.</summary>
    Task<IReadOnlyList<PerformanceCwvTrendRow>> ListCwvTrendAsync(Guid organizationId, Guid websiteId, PerformanceCwvFilter filter, int take, CancellationToken ct = default);
    Task<int> CountPagesMeasuredAsync(Guid organizationId, Guid websiteId, Guid? auditId, CancellationToken ct = default);
    Task<DateTimeOffset?> GetLastMeasuredAtAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default);

    Task<(IReadOnlyList<PerformanceIssueRow> Items, long Total)> ListIssuesAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, int offset, int take, CancellationToken ct = default);
    /// <summary>All issues of an audit (optionally one page), strongest savings first, for recommendation generation.</summary>
    Task<IReadOnlyList<PerformanceIssueRow>> ListAuditIssuesAsync(Guid organizationId, Guid websiteId, Guid auditId, Guid? crawlPageId, CancellationToken ct = default);
    Task<int> CountIssuesAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default);

    Task<(IReadOnlyList<PerformanceRecommendationRow> Items, long Total)> ListRecommendationsAsync(Guid organizationId, Guid websiteId, PerformanceRecommendationFilter filter, int offset, int take, CancellationToken ct = default);
    Task<PerformanceRecommendationRow?> GetRecommendationAsync(Guid organizationId, Guid websiteId, Guid recommendationId, CancellationToken ct = default);
    Task<int> CountRecommendationsAsync(Guid organizationId, Guid websiteId, Guid? crawlPageId, Guid? auditId, CancellationToken ct = default);
}
