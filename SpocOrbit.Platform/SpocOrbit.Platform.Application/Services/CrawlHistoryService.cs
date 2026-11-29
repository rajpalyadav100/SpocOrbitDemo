using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>DG-ON-002: crawl job detail (counts, progress, elapsed) and paged history, derived entirely from persisted data.</summary>
public sealed class CrawlHistoryService : ICrawlHistoryService
{
    private const int DefaultPageSize = 10;
    private const int MaxPageSize = 100;

    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly IClock _clock;
    private readonly IPostCrawlRunRepository _postRuns;
    private readonly IAuditNotificationRepository _moduleRuns;

    public CrawlHistoryService(ICrawlRunRepository runs, IWebsiteRepository websites, IClock clock,
        IPostCrawlRunRepository postRuns, IAuditNotificationRepository moduleRuns)
    {
        _runs = runs;
        _websites = websites;
        _clock = clock;
        _postRuns = postRuns;
        _moduleRuns = moduleRuns;
    }

    public async Task<CrawlJobDetailDto> GetJobAsync(Guid organizationId, Guid websiteId, Guid jobId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        // Another tenant's job, or a job of another website, is indistinguishable from a missing one (404).
        var job = await _runs.GetDetailAsync(organizationId, jobId, ct);
        if (job is null || job.WebsiteId != websiteId)
        {
            throw new NotFoundException("Crawl job", jobId);
        }

        var status = (CrawlJobStatus)job.Status;
        var end = job.CompletedAt ?? job.CancelledAt ?? _clock.UtcNow;
        var elapsed = job.StartedAt is { } start ? Math.Max(0, (long)(end - start).TotalSeconds) : 0;

        return new CrawlJobDetailDto(
            job.Id, job.WebsiteId, status.ToString(), job.RequestedAt, job.StartedAt, job.CompletedAt, job.CancelledAt,
            CrawlProgress.Percent(status, job.PagesDiscovered, job.PagesCrawled, job.PagesSkipped, job.PagesFailed, job.PagesSkippedLimit ?? 0),
            new CrawlCountsDto(job.PagesDiscovered, job.PagesQueued, job.PagesCrawled, job.PagesSkipped, job.PagesFailed,
                job.UrlsFound, job.UrlsDuplicate, job.PagesSkippedLimit),
            elapsed, job.IssuesFound, job.RuleSetVersion, job.CrawlSourceSummary, job.Error,
            // DG-CRAWL-XXX: the run's effective plan page limit and why it stopped (a limit stop is not a failure)
            job.PageLimit, job.LimitReached, job.StopReason);
    }

    public async Task<PagedResult<CrawlHistoryItemDto>> ListHistoryAsync(Guid organizationId, Guid websiteId, int page, int pageSize,
        CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        var safePage = Math.Max(1, page);
        var safeSize = pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);
        var (rows, total) = await _runs.ListPagedAsync(organizationId, websiteId, safePage, safeSize, ct);

        var items = rows.Select(r => new CrawlHistoryItemDto(
            r.Id, r.RequestedAt, r.StartedAt, r.CompletedAt, r.PagesDiscovered, r.PagesCrawled, r.IssuesFound,
            ((CrawlJobStatus)r.Status).ToString(), r.PagesSkippedLimit, r.LimitReached, AuditCodes.Format(r.RequestedAt, r.AuditSequence))).ToList();
        return new PagedResult<CrawlHistoryItemDto>(items, safePage, safeSize, total);
    }

    public async Task<CrawlPostRunsDto> GetPostRunsAsync(Guid organizationId, Guid websiteId, Guid jobId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        // GAP-08: same ownership rule as GetJobAsync: another tenant's job, or a job of another website, is a 404.
        var job = await _runs.GetDetailAsync(organizationId, jobId, ct);
        if (job is null || job.WebsiteId != websiteId)
        {
            throw new NotFoundException("Crawl job", jobId);
        }

        var postRun = await _postRuns.GetByJobAsync(organizationId, jobId, ct);
        if (postRun is null)
        {
            return new CrawlPostRunsDto(jobId, null, null, Array.Empty<CrawlPostRunModuleDto>());
        }

        var moduleRuns = await _moduleRuns.GetJobModuleResultsAsync(organizationId, jobId, ct);
        return new CrawlPostRunsDto(jobId, postRun.Status, postRun.CompletedAt, PostCrawlOutcomes.BuildModules(postRun, moduleRuns));
    }

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
    }
}
