using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Crawling;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;

namespace SpocOrbit.Platform.Application.Services;

public sealed class CrawlService : ICrawlService
{
    private readonly ICrawlJobRepository _jobs;
    private readonly ICrawlScheduleRepository _schedules;
    private readonly IWebsiteRepository _websites;
    private readonly IWebsiteVerificationService _verification;
    private readonly IClock _clock;
    private readonly ICrawlConfigurationRepository _configs;
    private readonly IEntitlementService _entitlements;
    private readonly CrawlerOptions _options;

    public CrawlService(
        ICrawlJobRepository jobs,
        ICrawlScheduleRepository schedules,
        IWebsiteRepository websites,
        IWebsiteVerificationService verification,
        IClock clock,
        ICrawlConfigurationRepository configs,
        IEntitlementService entitlements,
        CrawlerOptions options)
    {
        _jobs = jobs;
        _schedules = schedules;
        _websites = websites;
        _verification = verification;
        _clock = clock;
        _configs = configs;
        _entitlements = entitlements;
        _options = options;
    }

    public async Task<CrawlJobDto> CreateJobAsync(Guid organizationId, Guid websiteId, CreateCrawlJobInput input, CancellationToken ct = default)
    {
        // Tenant + existence + "unverified sites cannot perform unrestricted monitoring" (DG-WEB-002 guard).
        await _verification.EnsureVerifiedAsync(organizationId, websiteId, ct);

        // Idempotency by client key: return the existing job instead of creating a duplicate.
        if (!string.IsNullOrWhiteSpace(input.IdempotencyKey))
        {
            var existingByKey = await _jobs.GetByIdempotencyKeyAsync(websiteId, input.IdempotencyKey!, ct);
            if (existingByKey is not null)
            {
                return ToDto(existingByKey);
            }
        }

        // Duplicate-job prevention: at most one active (Pending/Running) job per website.
        var active = await _jobs.GetActiveByWebsiteAsync(websiteId, ct);
        if (active is not null)
        {
            return ToDto(active);
        }

        // DG-ON-002: resolve the configuration (must belong to this tenant AND website) and snapshot the effective run options.
        var website = await _websites.GetAsync(organizationId, websiteId, ct) ?? throw new NotFoundException("Website", websiteId);
        var config = input.ConfigurationId is { } configId
            ? await _configs.GetAsync(organizationId, configId, ct)
            : await _configs.GetByWebsiteAsync(organizationId, websiteId, ct);
        if (input.ConfigurationId is { } requested && (config is null || config.WebsiteId != websiteId))
        {
            throw new NotFoundException("Crawl configuration", requested);
        }

        // BILL-XXX: a new job is one scan against the effective plan's monthly quota (replays above consume nothing).
        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.MonthlyScans, 1, ct);

        // GAP-14: at least one crawled page must be left this month; the job's page budget is capped at what remains.
        // A missing or disabled pages-per-website row now blocks the crawl instead of meaning unlimited (D2).
        await _entitlements.EnsureWithinLimitAsync(organizationId, FeatureCodes.OnPagePagesPerMonth, 1, ct);
        var planMax = await PlanLimitLookup.RequireMaxPagesPerWebsiteAsync(_entitlements, organizationId, ct);
        var monthlyRemaining = await PlanLimitLookup.MonthlyPagesRemainingAsync(_entitlements, organizationId, ct);
        if (monthlyRemaining is { } remaining)
        {
            planMax = Math.Min(planMax ?? long.MaxValue, Math.Max(1, remaining));
        }
        var runOptions = BuildRunOptions(website.Url, config, input, planMax);

        var job = new CrawlJob
        {
            WebsiteId = websiteId,
            OrganizationId = organizationId,
            ScheduleId = input.ScheduleId,
            Status = CrawlJobStatus.Pending,
            IdempotencyKey = string.IsNullOrWhiteSpace(input.IdempotencyKey) ? null : input.IdempotencyKey!.Trim(),
            RequestedAt = _clock.UtcNow,
            AuditConfigurationId = config?.Id,
            // GAP-05: the rule set belongs to the system, not to a saved setting (saved settings pinned the version they were saved with).
            RuleSetVersion = _options.RuleSetVersion,
            CrawlSourceSummary = runOptions.SourceSummary(),
            OptionsJson = runOptions.ToJson()
        };
        await _jobs.AddAsync(job, ct);
        await _entitlements.RecordUsageAsync(organizationId, FeatureCodes.MonthlyScans, 1, null, $"crawl_job:{job.Id}", ct);

        return ToDto(job);
    }

    public async Task<CrawlJobDto> CancelJobAsync(Guid organizationId, Guid jobId, CancellationToken ct = default)
        => await TransitionAsync(organizationId, jobId, CrawlJobStatus.Cancelled, ct);

    public async Task<CrawlJobDto> TransitionAsync(Guid organizationId, Guid jobId, CrawlJobStatus target, CancellationToken ct = default)
    {
        var job = await _jobs.GetAsync(organizationId, jobId, ct)
                  ?? throw new NotFoundException("Crawl job", jobId);

        var from = (CrawlJobStatus)job.Status;
        if (!CrawlStateMachine.CanTransition(from, target))
        {
            throw new ConflictException($"Cannot move a crawl job from {from} to {target}.");
        }

        var now = _clock.UtcNow;
        DateTimeOffset? startedAt = target == CrawlJobStatus.Running ? now : null;
        DateTimeOffset? completedAt = CrawlStateMachine.IsTerminal(target) ? now : null;

        // Optimistic: only transitions if the row is still in `from` (guards concurrent updates).
        // GAP-15: a user transition (e.g. cancel) is not lease-guarded; the runner notices it through its status poll.
        var affected = await _jobs.TransitionStatusAsync(jobId, (int)from, (int)target, startedAt, completedAt, null, leaseOwner: null, ct);
        if (affected == 0)
        {
            throw new ConflictException("The crawl job changed state; refresh and try again.");
        }

        var updated = await _jobs.GetAsync(organizationId, jobId, ct)!;
        return ToDto(updated!);
    }

    public async Task<IReadOnlyList<CrawlJobDto>> ListJobsAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var rows = await _jobs.ListByWebsiteAsync(organizationId, websiteId, 50, ct);
        return rows.Select(ToDto).ToList();
    }

    public async Task<CrawlStatusDto> GetStatusAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);
        var latest = await _jobs.GetLatestByWebsiteAsync(organizationId, websiteId, ct);
        var schedule = await _schedules.GetByWebsiteAsync(websiteId, ct);
        // "Last crawl" is the last crawl that finished successfully. While a newer job is queued or running (or the newest one
        // failed), the latest job has no completion time, so take it from the latest completed job instead of showing none.
        var lastCompletedAt = latest is { Status: (int)CrawlJobStatus.Completed, CompletedAt: not null }
            ? latest.CompletedAt
            : (await _jobs.GetLatestCompletedByWebsiteAsync(organizationId, websiteId, ct))?.CompletedAt;

        return new CrawlStatusDto(
            websiteId,
            latest is null ? null : ToDto(latest),
            lastCompletedAt,
            schedule is null ? null : ToScheduleDto(schedule));
    }

    /// <remarks>Deprecated (GAP-09): no longer called; schedules are written by <see cref="OnPageSettingsService.SaveScheduleAsync"/>.</remarks>
    public async Task<CrawlScheduleDto> SetScheduleAsync(Guid organizationId, Guid websiteId, SetScheduleInput input, CancellationToken ct = default)
    {
        await EnsureWebsiteAsync(organizationId, websiteId, ct);

        if (!System.Enum.TryParse<CrawlFrequency>((input.Frequency ?? string.Empty).Trim(), ignoreCase: true, out var frequency))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["frequency"] = new[] { "Frequency must be Manual, Daily, Weekly or Monthly." }
            });
        }

        var now = _clock.UtcNow;
        DateTimeOffset? nextRun = frequency switch
        {
            CrawlFrequency.Daily => now.AddDays(1),
            CrawlFrequency.Weekly => now.AddDays(7),
            CrawlFrequency.Monthly => now.AddMonths(1), // GAP-30
            _ => null
        };

        var existing = await _schedules.GetByWebsiteAsync(websiteId, ct);
        var schedule = new CrawlSchedule
        {
            WebsiteId = websiteId,
            OrganizationId = organizationId,
            Frequency = frequency,
            Enabled = frequency != CrawlFrequency.Manual,
            NextRunAt = nextRun,
            LastRunAt = existing?.LastRunAt
        };
        await _schedules.UpsertAsync(schedule, ct);

        return new CrawlScheduleDto(frequency.ToString(), schedule.Enabled, nextRun, existing?.LastRunAt);
    }

    // ---- helpers ----

    /// <summary>
    /// DG-ON-002: effective options for one run = saved configuration (or safe defaults) with the request's optional source/seed
    /// overrides, clamped to the server ceilings and the plan page limit. Seeds are validated against the website's domain policy.
    /// </summary>
    private CrawlRunOptions BuildRunOptions(string websiteUrl, CrawlConfigurationRow? config, CreateCrawlJobInput input, long? planMax)
    {
        var raw = config is null
            ? CrawlConfigurationRules.Defaults(_options, planMax)
            : new CrawlLimitsDto(config.MaxPages, config.MaxDepth, config.TimeLimitSeconds, config.MaxPageSizeBytes,
                config.MaxConcurrency, config.RequestsPerHostSecond);
        var limits = CrawlConfigurationRules.Clamp(raw, _options, planMax);

        var allowedDomains = CrawlConfigurationService.ReadList(config?.AllowedDomainsJson);
        var seedInput = input.SeedUrls ?? CrawlConfigurationService.ReadList(config?.SeedUrlsJson);

        IReadOnlyList<string> seeds = Array.Empty<string>();
        if (seedInput.Count > 0 && Uri.TryCreate(websiteUrl, UriKind.Absolute, out var site))
        {
            var (valid, errors) = CrawlConfigurationRules.ValidateSeedUrls(seedInput, site, allowedDomains, _options);
            if (errors.Count > 0)
            {
                throw new ValidationException(errors);
            }
            seeds = valid;
        }

        var homepage = input.Sources?.Homepage ?? config?.DiscoverHomepage ?? true;
        var sitemap = input.Sources?.Sitemap ?? config?.DiscoverSitemap ?? true;
        var seedSource = input.Sources?.SeedUrls ?? config?.DiscoverSeedUrls ?? true;
        if (!homepage && !sitemap && !(seedSource && seeds.Count > 0))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["sources"] = new[] { "Enable at least one discovery source that has URLs to crawl." }
            });
        }

        return new CrawlRunOptions(
            limits.MaxPages, limits.MaxDepth, limits.TimeLimitSeconds, limits.MaxPageSizeBytes, limits.MaxConcurrency,
            (double)limits.RequestsPerHostSecond, homepage, sitemap, seedSource, seeds, allowedDomains,
            config?.RespectRobotsTxt ?? true, config?.FollowRedirects ?? true,
            // DG-ON-017: crawl-settings scope and retry options (null without saved settings = previous behaviour)
            SourceMode: CrawlSourceModes.Find(config?.CrawlSourceMode),
            SitemapUrl: config?.SitemapUrl,
            IncludePatterns: NullIfEmpty(CrawlConfigurationService.ReadList(config?.IncludePatternsJson)),
            ExcludePatterns: NullIfEmpty(CrawlConfigurationService.ReadList(config?.ExcludePatternsJson)),
            MaxRetries: config is null ? null
                : config.RetryFailedPages ? Math.Clamp(config.MaxPageRetries ?? _options.MaxRetries, 0, _options.ServerMaxRetries) : 0);
    }

    private static IReadOnlyList<string>? NullIfEmpty(IReadOnlyList<string> list) => list.Count == 0 ? null : list;

    private async Task EnsureWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct)
    {
        _ = await _websites.GetAsync(organizationId, websiteId, ct)
            ?? throw new NotFoundException("Website", websiteId);
    }

    private static CrawlJobDto ToDto(CrawlJobRow r) => new(
        r.Id, r.WebsiteId, ((CrawlJobStatus)r.Status).ToString(),
        r.RequestedAt, r.StartedAt, r.CompletedAt, r.PagesCrawled, r.Error,
        r.PagesDiscovered, r.PagesQueued, r.PagesSkipped, r.PagesFailed, r.CancelledAt,
        // DG-CRAWL-XXX: authoritative per-job metrics (null for jobs that ran before they existed)
        r.UrlsFound, r.UrlsDuplicate, r.PagesSkippedLimit, r.PageLimit, r.LimitReached, r.StopReason);

    private static CrawlJobDto ToDto(CrawlJob j) => new(
        j.Id, j.WebsiteId, j.Status.ToString(),
        j.RequestedAt, j.StartedAt, j.CompletedAt, j.PagesCrawled, j.Error);

    private static CrawlScheduleDto ToScheduleDto(CrawlScheduleRow r) => new(
        ((CrawlFrequency)r.Frequency).ToString(), r.Enabled, r.NextRunAt, r.LastRunAt);
}
