using SpocOrbit.Platform.Application.Models.Monitoring;

namespace SpocOrbit.Platform.Application.Ports.In;

public interface IRegressionEngine
{
    /// <summary>Called once, right after a crawl job completes (DG-MON-001). Compares this job's
    /// findings against the previous completed job's for the same website and persists the
    /// classification. Best-effort: never throws — a comparison failure must not fail the crawl job
    /// that already succeeded.</summary>
    /// <param name="finishedModules">
    /// GAP-38: the post-crawl modules that finished for this job. Absent SEO findings owned by any other module are carried forward as
    /// Unchanged instead of Resolved/NotRechecked. Empty = no module finished; null = no filtering (legacy).
    /// </param>
    Task RunComparisonAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default,
        IReadOnlySet<string>? finishedModules = null);

    Task<ComparisonSummaryDto?> GetLatestAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);

    Task<IReadOnlyList<ComparisonSummaryDto>> GetHistoryAsync(Guid organizationId, Guid websiteId, int limit,
        CancellationToken ct = default);

    Task<ComparisonDetailDto> GetDetailAsync(Guid organizationId, Guid websiteId, Guid comparisonId,
        string? classification, CancellationToken ct = default);
}
