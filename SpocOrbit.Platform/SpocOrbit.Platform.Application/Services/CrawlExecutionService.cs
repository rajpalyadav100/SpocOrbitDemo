using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Text.Json;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Crawling;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Enum;
using Microsoft.Extensions.Logging;

namespace SpocOrbit.Platform.Application.Services;

/// <summary>
/// Executes a claimed (Running) crawl job (DG-CRAWL-003, extended by DG-ON-002): seeds the queue from the enabled discovery
/// sources (homepage, sitemap, seed URLs), then crawls breadth-first with bounded concurrency, per-host pacing, robots.txt,
/// page/depth/time/size limits, bounded retry of transient failures, cancellation polling and incremental progress counters.
/// DG-CRAWL-XXX: URLs are deduplicated by one identity key per job (<see cref="UrlNormalizer.IdentityKey"/>, including
/// redirect targets) and the effective plan's pages-per-website allowance is enforced when a fetch is scheduled: fetch attempts
/// (fetched + failed) consume it, policy skips and duplicates do not. Every unique eligible URL ends as exactly one persisted
/// page (Fetched, Failed or Skipped) or, once the allowance is used up, in the skipped-by-limit counter.
/// </summary>
public sealed class CrawlExecutionService : ICrawlExecutionService
{
    private readonly IPageFetcherResolver _fetchers;
    private readonly ICrawlJobRepository _jobs;
    private readonly ICrawlPageRepository _pages;
    private readonly ICrawlRunRepository _runs;
    private readonly IWebsiteRepository _websites;
    private readonly ISeoScanner _seo;
    private readonly IAccessibilityScanner _a11y;
    private readonly IPageFactsExtractionService? _pageFacts;
    private readonly IAuditSnapshotService? _snapshots;
    private readonly IAuditNotificationService? _auditNotifications;
    private readonly IEntitlementService? _entitlements;
    private readonly IPostCrawlAnalysisService? _postCrawl;
    private readonly ICrawlSettingsRepository? _crawlSettings;
    private readonly IHostRateGate? _hostRateGate;
    private readonly IRegressionEngine _regressionEngine;
    private readonly IReportingService _reporting;
    private readonly ITextResourceFetcher _text;
    private readonly CrawlerOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<CrawlExecutionService> _logger;

    public CrawlExecutionService(
        IPageFetcherResolver fetchers,
        ICrawlJobRepository jobs,
        ICrawlPageRepository pages,
        ICrawlRunRepository runs,
        IWebsiteRepository websites,
        ISeoScanner seo,
        IAccessibilityScanner a11y,
        IRegressionEngine regressionEngine,
        IReportingService reporting,
        ITextResourceFetcher text,
        CrawlerOptions options,
        IClock clock,
        ILogger<CrawlExecutionService> logger,
        IPageFactsExtractionService? pageFacts = null,
        IAuditSnapshotService? snapshots = null,
        IAuditNotificationService? auditNotifications = null,
        IEntitlementService? entitlements = null,
        IPostCrawlAnalysisService? postCrawl = null,
        ICrawlSettingsRepository? crawlSettings = null,
        IHostRateGate? hostRateGate = null)
    {
        _crawlSettings = crawlSettings;
        _hostRateGate = hostRateGate;
        _entitlements = entitlements;
        _postCrawl = postCrawl;
        _snapshots = snapshots;
        _auditNotifications = auditNotifications;
        _fetchers = fetchers;
        _jobs = jobs;
        _pages = pages;
        _runs = runs;
        _websites = websites;
        _seo = seo;
        _a11y = a11y;
        _regressionEngine = regressionEngine;
        _reporting = reporting;
        _text = text;
        _options = options;
        _clock = clock;
        _logger = logger;
        _pageFacts = pageFacts;
    }

    public async Task ExecuteAsync(CrawlJobRow job, CancellationToken ct = default)
    {
        var holder = new RunHolder();
        try
        {
            var website = await _websites.GetAsync(job.OrganizationId, job.WebsiteId, ct);
            if (website is null || !Uri.TryCreate(website.Url, UriKind.Absolute, out var root))
            {
                await FailAsync(job, "Website URL is missing or invalid.", ct);
                return;
            }

            // The snapshot taken at job creation wins; jobs queued before DG-ON-002 fall back to the pre-existing behaviour.
            var run = CrawlRunOptions.TryParse(job.OptionsJson) ?? CrawlRunOptions.Legacy(_options);
            // DG-CRAWL-XXX: the plan may have changed since the job was queued (and legacy jobs have no plan clamp).
            (run, var planBound) = await ApplyPlanLimitAsync(job, run, ct);
            var fetcher = _fetchers.Resolve((WebsiteRenderMode)website.RenderMode);

            // A recovered job restarts cleanly: no duplicate pages, counters back to zero.
            // GAP-15: only while this runner still owns the job's lease; otherwise another runner has it and this one stops.
            if (!await _runs.ResetRunAsync(job.OrganizationId, job.Id, job.LeaseOwner, ct))
            {
                LogLeaseLost(job);
                return;
            }

            // Site-level SEO checks (e.g. sitemap) run once per job.
            await _seo.ScanSiteAsync(job.OrganizationId, job.WebsiteId, job.Id, root, ct);

            var (crawled, reason) = await CrawlAsync(job, root, run, fetcher, holder, ct);

            if (reason == StopReason.LeaseLost)
            {
                // GAP-15: another runner reclaimed the job; it owns every outcome (status, metrics, metering, notifications).
                LogLeaseLost(job);
                return;
            }

            if (reason == StopReason.Cancelled)
            {
                // The job row is already Cancelled (the user's transition); never overwrite it or run post-crawl analysis.
                await _runs.SaveRunMetricsAsync(job.OrganizationId, job.Id, job.LeaseOwner, Metrics(holder.Context, CrawlStopReason.Cancelled), ct);
                _logger.LogInformation("Crawl job {JobId} cancelled after {Pages} crawled page(s)", job.Id, crawled);
                return;
            }

            // DG-CRAWL-XXX: reaching a page cap is a normal completion (no error text), reported via stop_reason. Only a cap
            // equal to the plan's allowance is a plan limit; a lower cap from the crawl settings is reported as such.
            var stop = reason == StopReason.TimeLimit ? CrawlStopReason.TimeLimit
                : holder.Context is { LimitReached: true } ? (planBound ? CrawlStopReason.PageLimitReached : CrawlStopReason.ConfiguredLimitReached)
                : CrawlStopReason.Completed;
            await _jobs.SetPagesCrawledAsync(job.Id, crawled, job.LeaseOwner, ct);
            await _runs.SaveRunMetricsAsync(job.OrganizationId, job.Id, job.LeaseOwner, Metrics(holder.Context, stop), ct);
            var completed = await _jobs.TransitionStatusAsync(job.Id, (int)CrawlJobStatus.Running, (int)CrawlJobStatus.Completed,
                null, _clock.UtcNow, reason == StopReason.TimeLimit ? "Stopped at the configured time limit." : null, job.LeaseOwner, ct);
            // GAP-14: crawled pages are metered once, by the runner that won the Running -> Completed transition.
            if (completed == 1)
            {
                await RecordCrawledPagesAsync(job, crawled, ct);
            }

            // DG-ON-XXX: queue the website's selected On-Page analyses (manual and scheduled crawls alike). Best-effort: a scheduling
            // problem never changes the completed job; the analyses can still be run from their tabs.
            // GAP-33/GAP-37: when a post-crawl run exists it runs the regression comparison, takes the audit snapshot and processes the
            // comparison (alerts, weekly report) after the analyses finished (their findings are written only then); a failed scheduling
            // leaves deferToPostCrawl false, so all three still run below.
            var deferToPostCrawl = false;
            if (_postCrawl is not null)
            {
                try
                {
                    deferToPostCrawl = await _postCrawl.ScheduleAsync(job.OrganizationId, job.WebsiteId, job.Id, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Crawl job {JobId}: post-crawl analyses could not be scheduled", job.Id);
                }
            }

            // DG-MON-001: classify this crawl's findings against the previous one now that the job
            // is Completed and every finding it touched has crawl_job_id = this job's id — reading
            // any earlier would miss pages the crawl hadn't gotten to yet.
            // GAP-37: skipped when the post-crawl run takes it (see above).
            // GAP-38: without a post-crawl run no module ran for this job, so none of their issues may be resolved here.
            if (!deferToPostCrawl)
            {
                await _regressionEngine.RunComparisonAsync(job.OrganizationId, job.WebsiteId, job.Id, ct, FrozenSet<string>.Empty);
            }

            // DG-ON-013: freeze this completed audit as an immutable snapshot and record issue lifecycle transitions.
            // Only reached for Completed jobs (cancelled/failed return or throw above); best-effort and idempotent.
            // GAP-33: skipped when the post-crawl run takes it (see above).
            if (_snapshots is not null && !deferToPostCrawl)
            {
                await _snapshots.CreateForCompletedJobAsync(job.OrganizationId, job.WebsiteId, job.Id, ct, FrozenSet<string>.Empty);
            }

            // DG-MON-002: react to the comparison just saved — critical alerts fire immediately,
            // weekly reports only when due. Best-effort, same as the regression engine above.
            // GAP-37: skipped when the post-crawl run takes it (see above).
            if (!deferToPostCrawl)
            {
                await _reporting.ProcessComparisonAsync(job.OrganizationId, job.WebsiteId, ct);
            }

            // DG-ON-013 F2: audit completed/partial and new/resolved/regressed issue notices (best-effort, deduped per audit).
            if (_auditNotifications is not null)
            {
                await _auditNotifications.NotifyJobFinishedAsync(job.OrganizationId, job.WebsiteId, job.Id, ct);
                // DG-ON-018: crawl report. Sent now only when no post-crawl run was scheduled; otherwise the post-crawl worker sends
                // it once module outcomes are final. Best-effort and deduped per recipient and job.
                await _auditNotifications.NotifyCrawlReportAsync(job.OrganizationId, job.WebsiteId, job.Id, ct);
            }

            _logger.LogInformation("Crawl job {JobId} completed: {Pages} page(s) for website {WebsiteId} (stop reason {Reason})",
                job.Id, crawled, job.WebsiteId, reason);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Host shutting down: leave the job Running; the runner re-queues it once its heartbeat goes stale.
            _logger.LogWarning("Crawl job {JobId} interrupted by shutdown", job.Id);
            throw;
        }
        catch (Exception ex)
        {
            if (holder.Context is { LeaseLost: true })
            {
                // GAP-15: the job belongs to another runner now; failing or notifying from here would overwrite its run.
                _logger.LogWarning(ex, "Crawl job {JobId} errored after its lease was lost; leaving the job to its new runner", job.Id);
                return;
            }

            // A fatal error must not crash the worker; mark the job Failed and move on.
            _logger.LogError(ex, "Crawl job {JobId} failed", job.Id);
            await FailAsync(job, Truncate(ex.Message), ct, holder.Context?.Crawled ?? 0);
            await SaveFailedMetricsAsync(job, holder.Context, ct);
        }
    }

    // ---- DG-CRAWL-XXX: plan page limit and run metrics ----

    /// <summary>
    /// Re-resolves the organization's pages-per-website limit from the existing entitlement service and runs with the lower of
    /// the job's snapshot and the current plan. A failed lookup, or a plan without a page limit, keeps the snapshot (already
    /// plan-clamped at creation), so the run never widens. GAP-03: a missing or disabled plan row resolves to 0 (fail-closed), which
    /// caps the run at a single page and reports it as a plan limit.
    /// <c>PlanBound</c> is true when the effective page cap is the plan's allowance (so reaching it is a plan limit).
    /// </summary>
    private async Task<(CrawlRunOptions Run, bool PlanBound)> ApplyPlanLimitAsync(CrawlJobRow job, CrawlRunOptions run, CancellationToken ct)
    {
        if (_entitlements is null)
        {
            return (run, false);
        }

        long? planMax;
        try
        {
            planMax = await PlanLimitLookup.MaxPagesPerWebsiteAsync(_entitlements, job.OrganizationId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Crawl job {JobId}: plan page limit lookup failed; using the job's limit {Limit}", job.Id, run.MaxPages);
            return (run, false);
        }

        if (planMax is not { } plan)
        {
            _logger.LogInformation("Crawl job {JobId}: plan has no page limit; using the job's limit {Limit}", job.Id, run.MaxPages);
            return (run, false);
        }

        var effective = (int)Math.Max(1, Math.Min(run.MaxPages, plan));
        var planBound = effective >= plan;
        return (effective == run.MaxPages ? run : run with { MaxPages = effective }, planBound);
    }

    private static CrawlRunMetrics Metrics(RunContext? ctx, CrawlStopReason? stop)
    {
        var reason = stop?.ToString();
        if (ctx is null)
        {
            return new CrawlRunMetrics(0, 0, 0, null, false, reason);
        }
        lock (ctx.Gate)
        {
            return new CrawlRunMetrics(ctx.UrlsFound, ctx.Duplicates, ctx.SkippedByLimit, ctx.Options.MaxPages, ctx.LimitReached, reason);
        }
    }

    /// <summary>Best-effort: a failed run still records how far it got; never throws out of the failure path.</summary>
    private async Task SaveFailedMetricsAsync(CrawlJobRow job, RunContext? ctx, CancellationToken ct)
    {
        try
        {
            await _runs.SaveRunMetricsAsync(job.OrganizationId, job.Id, job.LeaseOwner, Metrics(ctx, CrawlStopReason.Failed), ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Crawl job {JobId}: could not persist run metrics after failure", job.Id);
        }
    }

    // ---- orchestration ----

    private async Task<(int Crawled, StopReason Reason)> CrawlAsync(
        CrawlJobRow job, Uri root, CrawlRunOptions opt, IPageFetcher fetcher, RunHolder holder, CancellationToken ct)
    {
        using var timeCts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(1, opt.TimeLimitSeconds)));
        using var cancelCts = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeCts.Token, cancelCts.Token);
        var ctx = new RunContext(job, root, opt, fetcher, new HostRateLimiter(opt.RequestsPerHostSecond), timeCts, cancelCts, linked.Token);
        holder.Context = ctx;

        // GAP-15: renew the lease after the reset and the site-level scan, so a long scan never lets another runner reclaim the job.
        await FlushAsync(ctx, force: true, ct);

        try
        {
            await DiscoverAsync(ctx, ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && ctx.Reason != StopReason.None)
        {
            // Stopped while discovering; whatever was queued is handled below.
        }

        var concurrency = Math.Max(1, opt.MaxConcurrency);
        while (ctx.Reason == StopReason.None)
        {
            var batch = new List<Candidate>();
            lock (ctx.Gate)
            {
                while (batch.Count < concurrency && ctx.Frontier.Count > 0)
                {
                    var next = ctx.Frontier.Peek();
                    if (ctx.Fetched.Contains(next.Key))
                    {
                        // DG-CRAWL-XXX: already fetched as another URL's redirect target; never fetched or counted twice.
                        ctx.Frontier.Dequeue();
                        ctx.Queued--;
                        MarkDuplicate(ctx);
                        continue;
                    }
                    if (ctx.Attempts >= ctx.Options.MaxPages)
                    {
                        break; // the plan allowance is fully reserved
                    }
                    // DG-CRAWL-XXX: reserve one fetch of the allowance before scheduling. The whole batch completes before the next
                    // reservation, so parallel fetches can never exceed the limit; policy skips give their slot back.
                    ctx.Frontier.Dequeue();
                    ctx.Queued--;
                    ctx.Attempts++;
                    batch.Add(next);
                }

                if (batch.Count == 0 && ctx.Frontier.Count > 0)
                {
                    // Nothing in flight and no allowance left: the remaining unique eligible URLs are skipped by plan limit
                    // (counter only, no page rows).
                    while (ctx.Frontier.TryDequeue(out var left))
                    {
                        ctx.Queued--;
                        if (ctx.Fetched.Contains(left.Key))
                        {
                            MarkDuplicate(ctx);
                        }
                        else
                        {
                            ctx.SkippedByLimit++;
                        }
                    }
                    ctx.LimitReached = ctx.SkippedByLimit > 0;
                }
            }
            if (batch.Count == 0)
            {
                break;
            }
            await Task.WhenAll(batch.Select(c => ProcessAsync(ctx, c, ct)));
        }

        if (ctx.LimitReached)
        {
            _logger.LogWarning("Crawl job {JobId} reached the plan page limit {Limit}; {Skipped} eligible URL(s) were not fetched",
                job.Id, opt.MaxPages, ctx.SkippedByLimit);
        }

        // Whatever is still queued when the run stops: out of time = skipped with a reason, cancelled = dropped.
        while (true)
        {
            Candidate? left;
            lock (ctx.Gate)
            {
                if (!ctx.Frontier.TryDequeue(out var next))
                {
                    break;
                }
                ctx.Queued--;
                left = next;
            }
            if (ctx.Reason == StopReason.TimeLimit)
            {
                await RecordSkippedAsync(ctx, left, "Time limit reached.", ct);
            }
        }

        if (ctx.Reason != StopReason.LeaseLost)
        {
            await FlushAsync(ctx, force: true, ct);
        }
        return (ctx.Crawled, ctx.Reason);
    }

    private async Task DiscoverAsync(RunContext ctx, CancellationToken ct)
    {
        var opt = ctx.Options;
        var robots = RobotsPolicy.AllowAll;
        if (opt.RespectRobotsTxt || opt.DiscoverSitemap)
        {
            robots = await GetRobotsAsync(ctx, ctx.Root);
        }

        if (opt.DiscoverHomepage)
        {
            Enqueue(ctx, ctx.Root.ToString(), 0, CrawlDiscoverySource.Homepage);
        }

        if (opt.DiscoverSeedUrls)
        {
            foreach (var seed in opt.SeedUrls)
            {
                Enqueue(ctx, seed, 0, CrawlDiscoverySource.SeedUrl);
            }
        }

        if (opt.DiscoverSitemap)
        {
            // DG-ON-017: a sitemap chosen in the crawl settings is read first, then the ones robots.txt lists.
            var sitemaps = string.IsNullOrWhiteSpace(opt.SitemapUrl)
                ? robots.Sitemaps
                : new[] { opt.SitemapUrl! }.Concat(robots.Sitemaps).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var found = await new SitemapDiscovery(_text, _options).DiscoverAsync(
                ctx.Root, sitemaps,
                uri => HostPolicy.IsInScope(ctx.Root, uri, _options.AllowSubdomains, opt.AllowedDomains),
                // DG-CRAWL-XXX: discovery is bounded by the server frontier cap; the plan limit is enforced at fetch time.
                Math.Max(opt.MaxPages, _options.ServerMaxPages), ctx.Token);

            foreach (var url in found.Urls)
            {
                Enqueue(ctx, url, 0, CrawlDiscoverySource.Sitemap);
            }
            if (found.Problems.Count > 0)
            {
                // Sitemap problems never fail the crawl; log counts only (no URLs or addresses).
                _logger.LogWarning("Crawl job {JobId}: {Count} sitemap problem(s) during discovery", ctx.Job.Id, found.Problems.Count);
            }
        }

        // DG-ON-017: "Existing discovered URLs" re-crawls the pages fetched by the website's previous completed crawl.
        if (opt.SourceMode == CrawlSourceModes.ExistingUrls && _crawlSettings is not null)
        {
            var previous = await _crawlSettings.ListPreviousCrawlUrlsAsync(
                ctx.Job.OrganizationId, ctx.Job.WebsiteId, ctx.Job.Id, _options.ServerMaxPages, ct);
            foreach (var url in previous)
            {
                Enqueue(ctx, url, 0, CrawlDiscoverySource.SeedUrl);
            }
        }

        await FlushAsync(ctx, force: true, ct);
    }

    /// <summary>
    /// Normalises, scopes and de-duplicates a URL by its crawl identity, then queues it. DG-CRAWL-XXX: every valid in-scope
    /// candidate counts as found; a repeat of a known identity counts as a duplicate. The plan limit is not applied here (it is
    /// enforced when a fetch is scheduled); only the server frontier cap bounds how many unique URLs are kept.
    /// </summary>
    private bool Enqueue(RunContext ctx, string url, int depth, string source)
    {
        var normalized = UrlNormalizer.NormalizeForCrawl(url, ctx.Root);
        if (normalized is null || normalized.Length > 2048 || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
        {
            return false;
        }
        if (!HostPolicy.IsInScope(ctx.Root, uri, _options.AllowSubdomains, ctx.Options.AllowedDomains))
        {
            return false;
        }
        // DG-ON-017: include/exclude patterns from the crawl settings. A filtered URL is out of scope (not found, no allowance used);
        // the homepage is the crawl's entry point and is never filtered.
        if (source != CrawlDiscoverySource.Homepage && !ctx.IsAllowedByPatterns(uri))
        {
            return false;
        }
        var key = UrlNormalizer.IdentityKey(normalized, ctx.Root);
        if (key is null)
        {
            return false;
        }

        lock (ctx.Gate)
        {
            ctx.UrlsFound++;
            if (!ctx.Seen.Add(key))
            {
                ctx.Duplicates++;
                return false;
            }
            if (ctx.Discovered >= Math.Max(ctx.Options.MaxPages, _options.ServerMaxPages))
            {
                return false; // memory guard for the in-memory frontier
            }
            ctx.Discovered++;
            ctx.Queued++;
            ctx.Frontier.Enqueue(new Candidate(normalized, key, depth, source, _clock.UtcNow));
            return true;
        }
    }

    /// <summary>A URL counted as unique eligible turned out to be the same page as one already seen in this job. Caller holds the gate.</summary>
    private static void MarkDuplicate(RunContext ctx)
    {
        ctx.Discovered--;
        ctx.Duplicates++;
    }

    private async Task ProcessAsync(RunContext ctx, Candidate c, CancellationToken ct)
    {
        try
        {
            var stop = await CheckStopAsync(ctx, ct);
            if (stop == StopReason.TimeLimit)
            {
                await RecordSkippedAsync(ctx, c, "Time limit reached.", ct, reserved: true);
                return;
            }
            if (stop is StopReason.Cancelled or StopReason.LeaseLost)
            {
                return;
            }

            var uri = new Uri(c.Url);
            if (ctx.Options.RespectRobotsTxt)
            {
                var robots = await GetRobotsAsync(ctx, uri);
                if (!robots.IsAllowed(uri.PathAndQuery))
                {
                    // A robots exclusion is a policy skip, never a fetch failure.
                    await RecordSkippedAsync(ctx, c, "Blocked by robots.txt.", ct, reserved: true);
                    return;
                }
            }

            await PaceAsync(ctx, uri.Host);
            var result = await FetchWithRetryAsync(ctx, c.Url);

            if (result.ErrorKind == FetchErrorKind.Blocked)
            {
                await RecordSkippedAsync(ctx, c, "Blocked by network security policy.", ct, reserved: true);
                return;
            }
            if (result.Truncated)
            {
                await RecordSkippedAsync(ctx, c, "Response exceeds the size limit.", ct, result, reserved: true);
                return;
            }

            await RecordFetchedAsync(ctx, c, result, ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && ctx.Reason != StopReason.None)
        {
            // Aborted in flight by cancellation or the time limit: the second case still owes the URL a persisted outcome.
            if (ctx.Reason == StopReason.TimeLimit)
            {
                await RecordSkippedAsync(ctx, c, "Time limit reached.", ct, reserved: true);
            }
        }
    }

    // ---- fetching ----

    /// <summary>Longest host name the shared rate gate stores (crawl_host_rate_slots.host_key); longer hosts are paced in-process.</summary>
    private const int MaxHostKeyLength = 255;

    /// <summary>
    /// GAP-15: waits for this host's next request slot. The slot comes from the shared gate (all runner processes together keep the
    /// per-host rate); without a gate, with the option off, or when the gate fails, pacing falls back to this run's in-process limiter.
    /// Never fails the crawl; the wait is bounded by the run's token (time limit, cancellation, shutdown).
    /// </summary>
    private async Task PaceAsync(RunContext ctx, string host)
    {
        var rate = ctx.Options.RequestsPerHostSecond;
        if (_hostRateGate is null || !_options.SharedHostRateLimit || rate <= 0 || host.Length > MaxHostKeyLength)
        {
            await ctx.Limiter.WaitAsync(host, ctx.Token);
            return;
        }

        TimeSpan delay;
        try
        {
            delay = await _hostRateGate.ReserveAsync(host.ToLowerInvariant(), TimeSpan.FromSeconds(1d / rate), ctx.Token);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Logged once per run (no host or URL in the log); this run keeps pacing in-process.
            if (Interlocked.Exchange(ref ctx.GateFailed, 1) == 0)
            {
                _logger.LogWarning(ex, "Crawl job {JobId}: shared host rate limit unavailable; pacing in-process", ctx.Job.Id);
            }
            await ctx.Limiter.WaitAsync(host, ctx.Token);
            return;
        }

        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, ctx.Token);
        }
    }

    private async Task<FetchedPage> FetchWithRetryAsync(RunContext ctx, string url)
    {
        var attempt = 0;
        while (true)
        {
            var result = await FetchOnceAsync(ctx, url);
            // DG-ON-017: the website's retry setting (snapshotted on the job) within the server ceiling; older jobs use the global value.
            var maxRetries = Math.Clamp(ctx.Options.MaxRetries ?? _options.MaxRetries, 0, Math.Max(_options.MaxRetries, _options.ServerMaxRetries));
            if (!IsTransient(result) || attempt >= maxRetries)
            {
                return result;
            }

            attempt++;
            _logger.LogInformation("Crawl job {JobId}: retrying transient fetch failure (attempt {Attempt} of {Max})",
                ctx.Job.Id, attempt, maxRetries);
            var delay = _options.RetryBackoffMilliseconds * (1 << (attempt - 1));
            if (delay > 0)
            {
                await Task.Delay(delay, ctx.Token);
            }
        }
    }

    private async Task<FetchedPage> FetchOnceAsync(RunContext ctx, string url)
    {
        try
        {
            if (ctx.Fetcher is ILimitedPageFetcher limited)
            {
                return await limited.FetchAsync(url, new PageFetchLimits(ctx.Options.MaxPageSizeBytes, ctx.Options.FollowRedirects), ctx.Token);
            }
            return await ctx.Fetcher.FetchAsync(url, ctx.Token);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Per-page isolation: a failing page is recorded as Failed and never crashes the job. Details stay in the debug log.
            _logger.LogDebug(ex, "Fetch threw for a page of crawl job {JobId}", ctx.Job.Id);
            return new FetchedPage(url, null, null, "Fetch failed.");
        }
    }

    /// <summary>Only timeouts, network errors and 429/502/503/504 are retried; permanent and security failures never are.</summary>
    private static bool IsTransient(FetchedPage r) =>
        r.ErrorKind is FetchErrorKind.Timeout or FetchErrorKind.Network
        || r.StatusCode is 429 or 502 or 503 or 504;

    private Task<RobotsPolicy> GetRobotsAsync(RunContext ctx, Uri uri)
    {
        var authority = uri.GetLeftPart(UriPartial.Authority);
        // Controlled cache policy: one robots.txt fetch per host per job.
        return ctx.Robots.GetOrAdd(authority, a => new Lazy<Task<RobotsPolicy>>(() => LoadRobotsAsync(a, ctx.Token))).Value;
    }

    private async Task<RobotsPolicy> LoadRobotsAsync(string authority, CancellationToken token)
    {
        var fetched = await _text.FetchTextAsync(authority + "/robots.txt", _options.MaxRobotsBytes, token);
        return RobotsPolicy.FromFetch(fetched.StatusCode, fetched.Text, _options.UserAgent);
    }

    // ---- persistence of outcomes ----

    private async Task RecordFetchedAsync(RunContext ctx, Candidate c, FetchedPage result, CancellationToken ct)
    {
        // DG-CRAWL-XXX: a URL whose final (post-redirect) identity was already fetched in this job is the same page —
        // count it as a duplicate, give back its allowance slot, and do not persist or analyse it again.
        var finalNormalized = UrlNormalizer.NormalizeForCrawl(result.FinalUrl, ctx.Root);
        var finalKey = finalNormalized is null ? null : UrlNormalizer.IdentityKey(finalNormalized, ctx.Root);
        lock (ctx.Gate)
        {
            if (ctx.Fetched.Contains(c.Key) || (finalKey is not null && ctx.Fetched.Contains(finalKey)))
            {
                ctx.Attempts--;
                MarkDuplicate(ctx);
                return;
            }
            ctx.Fetched.Add(c.Key);
            if (finalKey is not null)
            {
                ctx.Fetched.Add(finalKey);
                ctx.Seen.Add(finalKey); // a later link to the redirect target counts as a duplicate, not a new page
            }
        }

        var now = _clock.UtcNow;
        var success = result.Error is null && result.StatusCode is >= 200 and < 400;
        IReadOnlyList<string> links = Array.Empty<string>();

        var page = NewPage(ctx, c, success ? CrawlPageStatus.Fetched : CrawlPageStatus.Failed, now);
        page.StatusCode = result.StatusCode;
        page.Error = SafeError(result);
        page.FetchedAt = now;
        page.FinalUrl = result.FinalUrl;
        page.RedirectChainJson = result.RedirectChain is { Count: > 0 } ? JsonSerializer.Serialize(result.RedirectChain) : null;
        page.ContentType = Truncate(result.ContentType, 200);
        page.ResponseBytes = result.ResponseBytes;

        if (success && result.Html is not null)
        {
            page.Title = HtmlAnalyzer.ExtractTitle(result.Html);
            page.ContentHash = HtmlAnalyzer.ContentHash(result.Html);
            if (c.Depth < ctx.Options.MaxDepth)
            {
                // Relative links resolve against the page they appear on (after redirects).
                var pageUri = Uri.TryCreate(result.FinalUrl, UriKind.Absolute, out var final) ? final : new Uri(c.Url);
                links = HtmlAnalyzer.ExtractLinks(result.Html, pageUri);
            }
        }

        if (!await _pages.AddAsync(page, ctx.Job.LeaseOwner, ct))
        {
            // The database already has this page for the job (ux_crawl_pages_job_urlkey, e.g. a recovered run): one page only.
            // GAP-15: also returned when the lease was lost; the next heartbeat then stops the run.
            lock (ctx.Gate)
            {
                ctx.Attempts--;
                MarkDuplicate(ctx);
            }
            return;
        }
        lock (ctx.Gate)
        {
            if (success) ctx.Crawled++; else ctx.Failed++;
        }

        // DG-ON-003: persist normalized page facts while the HTML is still in memory (raw HTML is never stored). Never throws.
        if (success && _pageFacts is not null)
        {
            await _pageFacts.RecordAsync(page.Id, result, ct);
        }

        foreach (var link in links)
        {
            Enqueue(ctx, link, c.Depth + 1, CrawlDiscoverySource.InternalLink);
        }

        // SEO rules analyse the fetched page (rules are pure; the scanner persists findings).
        await _seo.ScanPageAsync(ctx.Job.OrganizationId, ctx.Job.WebsiteId, ctx.Job.Id,
            new SeoPageContext(c.Url, result.FinalUrl, result.StatusCode, result.Html, ctx.Root), ct);

        // DG-A11Y-001: accessibility scan needs a live rendered DOM (axe-core runs in-browser),
        // so only attempted for pages that actually loaded. Best-effort — never fails the crawl job.
        if (success)
        {
            await _a11y.ScanPageAsync(ctx.Job.OrganizationId, ctx.Job.WebsiteId, ctx.Job.Id, result.FinalUrl, page.Id, c.Depth, ct);
        }
        else
        {
            await _a11y.RecordSkippedAsync(page.Id, Accessibility.A11yScanStatus.SkippedPageError, ct);
        }

        await FlushAsync(ctx, force: false, ct);
    }

    /// <param name="reserved">
    /// DG-CRAWL-XXX: true when the URL held an allowance slot (it was scheduled for fetching). Policy skips do not consume the
    /// plan allowance, so the slot is given back.
    /// </param>
    private async Task RecordSkippedAsync(RunContext ctx, Candidate c, string reason, CancellationToken ct, FetchedPage? result = null,
        bool reserved = false)
    {
        var now = _clock.UtcNow;
        var page = NewPage(ctx, c, CrawlPageStatus.Skipped, now);
        page.SkippedReason = reason;
        if (result is not null && result.ErrorKind != FetchErrorKind.Blocked)
        {
            page.StatusCode = result.StatusCode;
            page.ContentType = Truncate(result.ContentType, 200);
            page.ResponseBytes = result.ResponseBytes;
            page.FinalUrl = result.FinalUrl;
        }

        var inserted = await _pages.AddAsync(page, ctx.Job.LeaseOwner, ct);
        lock (ctx.Gate)
        {
            if (reserved)
            {
                ctx.Attempts--;
            }
            if (inserted)
            {
                ctx.Skipped++;
            }
            else
            {
                MarkDuplicate(ctx);
            }
        }
        await FlushAsync(ctx, force: false, ct);
    }

    private static CrawlPage NewPage(RunContext ctx, Candidate c, CrawlPageStatus status, DateTimeOffset now) => new()
    {
        CrawlJobId = ctx.Job.Id,
        Url = c.Url,
        Depth = c.Depth,
        Status = status,
        DiscoverySource = c.Source,
        DiscoveredAt = c.DiscoveredAt,
        QueuedAt = c.DiscoveredAt,
        CompletedAt = now,
        UrlKey = UrlNormalizer.UrlKey(c.Key)
    };

    /// <summary>Safe diagnostics only: generic text per failure kind, never raw exception messages, hosts or addresses.</summary>
    private static string? SafeError(FetchedPage r) => r.ErrorKind switch
    {
        FetchErrorKind.Timeout => "Request timed out.",
        FetchErrorKind.Network => "Network error.",
        FetchErrorKind.Invalid => "Invalid or unsupported URL.",
        FetchErrorKind.TooManyRedirects => "Too many redirects.",
        _ => r.Error is null ? null : Truncate(r.Error)
    };

    // ---- progress and cancellation ----

    /// <summary>Returns why the run must stop (None while it may continue). Re-reads the job status at most every poll interval.</summary>
    private async Task<StopReason> CheckStopAsync(RunContext ctx, CancellationToken ct)
    {
        if (ctx.Reason != StopReason.None)
        {
            return ctx.Reason;
        }

        var now = Environment.TickCount64;
        if (_options.CancelPollMilliseconds <= 0 || now - Interlocked.Read(ref ctx.LastPoll) >= _options.CancelPollMilliseconds)
        {
            Interlocked.Exchange(ref ctx.LastPoll, now);
            var status = await _runs.GetStatusAsync(ctx.Job.OrganizationId, ctx.Job.Id, ct);
            if (status is null || status == (int)CrawlJobStatus.Cancelled)
            {
                ctx.CancelCts.Cancel(); // also aborts requests that are already in flight
            }
        }
        return ctx.Reason;
    }

    private async Task FlushAsync(RunContext ctx, bool force, CancellationToken ct)
    {
        if (!force && Environment.TickCount64 - Interlocked.Read(ref ctx.LastFlush) < 1000)
        {
            return;
        }
        if (!await ctx.FlushGate.WaitAsync(force ? Timeout.Infinite : 0, ct))
        {
            return;
        }

        try
        {
            int discovered, queued, crawled, skipped, failed;
            lock (ctx.Gate)
            {
                (discovered, queued, crawled, skipped, failed) = (ctx.Discovered, ctx.Queued, ctx.Crawled, ctx.Skipped, ctx.Failed);
            }
            Interlocked.Exchange(ref ctx.LastFlush, Environment.TickCount64);
            // GAP-15: the heartbeat renews the lease; false means another runner reclaimed the job, so this run stops writing.
            if (!await _runs.UpdateProgressAsync(ctx.Job.OrganizationId, ctx.Job.Id, ctx.Job.LeaseOwner, LeaseSeconds,
                    discovered, queued, crawled, skipped, failed, _clock.UtcNow, ct))
            {
                MarkLeaseLost(ctx);
                return;
            }
            // DG-CRAWL-XXX: dedupe / plan-limit metrics stay consistent with the counters; the stop reason is written at the end.
            await _runs.SaveRunMetricsAsync(ctx.Job.OrganizationId, ctx.Job.Id, ctx.Job.LeaseOwner, Metrics(ctx, stop: null), ct);
        }
        finally
        {
            ctx.FlushGate.Release();
        }
    }

    /// <summary>GAP-15: lease renewal length (option, at least 60 seconds).</summary>
    private int LeaseSeconds => Math.Max(60, _options.LeaseSeconds);

    /// <summary>GAP-15: the job was reclaimed by another runner; stop this run (also aborts in-flight requests).</summary>
    private static void MarkLeaseLost(RunContext ctx)
    {
        ctx.LeaseLost = true;
        ctx.CancelCts.Cancel();
    }

    private void LogLeaseLost(CrawlJobRow job) =>
        _logger.LogWarning("Crawl job {JobId} lost its lease to another runner; this runner stops without changing the job", job.Id);

    /// <param name="crawledPages">GAP-14: pages fetched before the failure; metered once by the runner that wins the transition.</param>
    private async Task FailAsync(CrawlJobRow job, string error, CancellationToken ct, int crawledPages = 0)
    {
        var failed = await _jobs.TransitionStatusAsync(job.Id, (int)CrawlJobStatus.Running, (int)CrawlJobStatus.Failed,
            null, _clock.UtcNow, error, job.LeaseOwner, ct);
        if (failed == 1 && crawledPages > 0)
        {
            await RecordCrawledPagesAsync(job, crawledPages, ct);
        }

        // DG-ON-013 F2: tell opted-in administrators the audit failed (best-effort; never masks the failure handling above).
        if (_auditNotifications is not null)
        {
            await _auditNotifications.NotifyJobFinishedAsync(job.OrganizationId, job.WebsiteId, job.Id, ct);
            // DG-ON-018: concise failure report to opted-in administrators (best-effort; never changes the Failed status).
            await _auditNotifications.NotifyCrawlReportAsync(job.OrganizationId, job.WebsiteId, job.Id, ct);
        }
    }

    /// <summary>
    /// GAP-14: adds the job's crawled pages to the organization's <see cref="FeatureCodes.OnPagePagesPerMonth"/> usage. Best-effort:
    /// a metering problem is logged and never changes the job outcome. Callers invoke it only after winning the terminal transition,
    /// so a requeued or duplicated runner does not count the same job twice.
    /// </summary>
    private async Task RecordCrawledPagesAsync(CrawlJobRow job, int pages, CancellationToken ct)
    {
        if (_entitlements is null || pages <= 0)
        {
            return;
        }

        try
        {
            await _entitlements.RecordUsageAsync(job.OrganizationId, FeatureCodes.OnPagePagesPerMonth, pages, null, $"crawl_job:{job.Id}", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Crawl job {JobId}: crawled-page usage ({Pages}) could not be recorded", job.Id, pages);
        }
    }

    private static string Truncate(string s) => s.Length <= 500 ? s : s[..500];

    private static string? Truncate(string? s, int max) => s is null || s.Length <= max ? s : s[..max];

    // ---- run state ----

    /// <summary>GAP-15: <c>LeaseLost</c> = another runner reclaimed the job; internal only (never persisted as a stop reason).</summary>
    private enum StopReason { None, Cancelled, TimeLimit, LeaseLost }

    /// <param name="Key">DG-CRAWL-XXX: the URL's crawl identity (<see cref="UrlNormalizer.IdentityKey"/>).</param>
    private sealed record Candidate(string Url, string Key, int Depth, string Source, DateTimeOffset DiscoveredAt);

    /// <summary>DG-CRAWL-XXX: exposes the run state to <see cref="ExecuteAsync"/> so completion and failure paths persist the metrics.</summary>
    private sealed class RunHolder
    {
        public RunContext? Context { get; set; }
    }

    private sealed class RunContext
    {
        public RunContext(CrawlJobRow job, Uri root, CrawlRunOptions options, IPageFetcher fetcher, HostRateLimiter limiter,
            CancellationTokenSource timeCts, CancellationTokenSource cancelCts, CancellationToken token)
        {
            Job = job;
            Root = root;
            Options = options;
            Fetcher = fetcher;
            Limiter = limiter;
            TimeCts = timeCts;
            CancelCts = cancelCts;
            Token = token;
            Include = new UrlPatternSet(options.IncludePatterns ?? Array.Empty<string>());
            Exclude = new UrlPatternSet(options.ExcludePatterns ?? Array.Empty<string>());
        }

        /// <summary>DG-ON-017: include/exclude patterns, matched against the URL path and query.</summary>
        public UrlPatternSet Include { get; }
        public UrlPatternSet Exclude { get; }

        /// <summary>DG-ON-017: no include patterns = everything is included; an exclude match always wins.</summary>
        public bool IsAllowedByPatterns(Uri uri)
        {
            var path = uri.PathAndQuery;
            return (Include.IsEmpty || Include.IsMatch(path)) && !(Exclude.IsMatch(path));
        }

        public CrawlJobRow Job { get; }
        public Uri Root { get; }
        public CrawlRunOptions Options { get; }
        public IPageFetcher Fetcher { get; }
        public HostRateLimiter Limiter { get; }
        public CancellationTokenSource TimeCts { get; }
        public CancellationTokenSource CancelCts { get; }
        public CancellationToken Token { get; }

        public readonly object Gate = new();
        /// <summary>Identity keys known in this job (queued or processed).</summary>
        public readonly HashSet<string> Seen = new(StringComparer.Ordinal);
        /// <summary>DG-CRAWL-XXX: identity keys of pages already fetched, including their redirect targets.</summary>
        public readonly HashSet<string> Fetched = new(StringComparer.Ordinal);
        public readonly Queue<Candidate> Frontier = new();
        public readonly ConcurrentDictionary<string, Lazy<Task<RobotsPolicy>>> Robots = new(StringComparer.OrdinalIgnoreCase);
        public readonly SemaphoreSlim FlushGate = new(1, 1);
        public int Discovered, Queued, Crawled, Skipped, Failed;
        /// <summary>DG-CRAWL-XXX: found before dedupe, duplicates, skipped by plan limit, and allowance slots held (fetched + failed + in flight).</summary>
        public int UrlsFound, Duplicates, SkippedByLimit, Attempts;
        public bool LimitReached;
        public long LastPoll, LastFlush;
        /// <summary>GAP-15: set once a heartbeat finds the lease held by another runner.</summary>
        public volatile bool LeaseLost;
        /// <summary>GAP-15: 1 once the shared rate gate failed in this run (its warning is logged once).</summary>
        public int GateFailed;

        public StopReason Reason =>
            LeaseLost ? StopReason.LeaseLost
            : CancelCts.IsCancellationRequested ? StopReason.Cancelled
            : TimeCts.IsCancellationRequested ? StopReason.TimeLimit
            : StopReason.None;
    }
}
