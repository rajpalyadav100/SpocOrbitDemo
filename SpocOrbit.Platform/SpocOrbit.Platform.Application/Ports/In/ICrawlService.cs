using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// Crawl job/schedule use-cases (DG-CRAWL-001). Tenant-scoped; job creation requires a verified
/// website and prevents duplicate active jobs (idempotent).
/// </summary>
public interface ICrawlService
{
    Task<CrawlJobDto> CreateJobAsync(Guid organizationId, Guid websiteId, CreateCrawlJobInput input, CancellationToken ct = default);
    Task<CrawlJobDto> CancelJobAsync(Guid organizationId, Guid jobId, CancellationToken ct = default);
    Task<IReadOnlyList<CrawlJobDto>> ListJobsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    Task<CrawlStatusDto> GetStatusAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default);
    /// <summary>DG-CRAWL-002: frequency-only schedule write.</summary>
    /// <remarks>Deprecated (GAP-09): no longer called; schedules are written by <see cref="IOnPageSettingsService.SaveScheduleAsync"/>.</remarks>
    Task<CrawlScheduleDto> SetScheduleAsync(Guid organizationId, Guid websiteId, SetScheduleInput input, CancellationToken ct = default);

    /// <summary>Applies a validated status transition (used by the crawl worker). Enforces the state machine.</summary>
    Task<CrawlJobDto> TransitionAsync(Guid organizationId, Guid jobId, CrawlJobStatus target, CancellationToken ct = default);
}
