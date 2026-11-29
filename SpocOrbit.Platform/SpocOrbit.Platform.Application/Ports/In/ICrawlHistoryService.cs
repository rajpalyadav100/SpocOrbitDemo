using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>DG-ON-002: crawl job detail and paged history (all counts come from persisted data). Tenant-scoped.</summary>
public interface ICrawlHistoryService
{
    Task<CrawlJobDetailDto> GetJobAsync(Guid organizationId, Guid websiteId, Guid jobId, CancellationToken ct = default);

    Task<PagedResult<CrawlHistoryItemDto>> ListHistoryAsync(Guid organizationId, Guid websiteId, int page, int pageSize,
        CancellationToken ct = default);

    /// <summary>
    /// GAP-08: the crawl job's automatic post-crawl analyses, one entry per module (status, reason, finish time). Another tenant's job, or
    /// a job of another website, is not found (404); a job without a post-crawl run returns an empty module list.
    /// </summary>
    Task<CrawlPostRunsDto> GetPostRunsAsync(Guid organizationId, Guid websiteId, Guid jobId, CancellationToken ct = default);
}
