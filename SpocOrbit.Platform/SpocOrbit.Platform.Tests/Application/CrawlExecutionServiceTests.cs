using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for the DG-CRAWL-003 crawl orchestration using a fake fetcher (no network/DB).
/// Real HTTP behaviour (timeout, size cap, redirect/SSRF over the wire) is covered by the fetcher's
/// helper tests + integration tests.
/// </summary>
public sealed class CrawlExecutionServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();
    private const string Root = "https://example.com";

    private static (CrawlExecutionService svc, FakeFetcher fetcher, FakeJobs jobs, FakePages pages) Build(CrawlerOptions? opts = null)
    {
        var (svc, fetcher, jobs, pages, _, _) = BuildFull(opts);
        return (svc, fetcher, jobs, pages);
    }

    private static (CrawlExecutionService svc, FakeFetcher fetcher, FakeJobs jobs, FakePages pages, FakeCrawlRunRepo runs, FakeTextResourceFetcher text)
        BuildFull(CrawlerOptions? opts = null, SpocOrbit.Platform.Application.Ports.In.IAuditSnapshotService? snapshots = null,
            SpocOrbit.Platform.Application.Ports.In.IEntitlementService? entitlements = null, IHostRateGate? gate = null,
            SpocOrbit.Platform.Application.Ports.In.IPostCrawlAnalysisService? postCrawl = null,
            FakeRegressionEngine? regression = null, FakeReporting? reporting = null)
    {
        var fetcher = new FakeFetcher();
        var jobs = new FakeJobs();
        var pages = new FakePages();
        var runs = new FakeCrawlRunRepo();
        var text = new FakeTextResourceFetcher();
        var websites = new FakeWebsites();
        // Fast pacing/backoff/cancel-polling so the tests stay deterministic and quick.
        var svc = new CrawlExecutionService(new FakeResolver(fetcher), jobs, pages, runs, websites, new FakeSeo(), new FakeA11y(),
            regression ?? new FakeRegressionEngine(), reporting ?? new FakeReporting(),
            text,
            opts ?? new CrawlerOptions { MaxPages = 50, MaxDepth = 2, Concurrency = 2, DefaultRequestsPerHostSecond = 1000, RetryBackoffMilliseconds = 0, CancelPollMilliseconds = 0 },
            new SysClock(), NullLogger<CrawlExecutionService>.Instance, snapshots: snapshots, entitlements: entitlements, hostRateGate: gate,
            postCrawl: postCrawl);
        return (svc, fetcher, jobs, pages, runs, text);
    }

    private static CrawlJobRow Job(CrawlRunOptions? run = null) => new()
    {
        Id = Guid.NewGuid(), WebsiteId = WebsiteId, OrganizationId = Org, Status = (int)CrawlJobStatus.Running,
        OptionsJson = run?.ToJson()
    };

    private static CrawlRunOptions Run(bool homepage = true, bool sitemap = false, bool seeds = false, params string[] seedUrls) => new(
        MaxPages: 50, MaxDepth: 2, TimeLimitSeconds: 60, MaxPageSizeBytes: 1_048_576, MaxConcurrency: 2, RequestsPerHostSecond: 1000,
        DiscoverHomepage: homepage, DiscoverSitemap: sitemap, DiscoverSeedUrls: seeds, SeedUrls: seedUrls,
        AllowedDomains: Array.Empty<string>(), RespectRobotsTxt: true, FollowRedirects: true);

    private static string Page(params string[] hrefs)
        => "<html><title>P</title>" + string.Concat(hrefs.Select(h => $"<a href=\"{h}\">l</a>")) + "</html>";

    [Fact]
    public async Task Execute_CompletedJob_CreatesAuditSnapshotAfterwards()
    {
        var snapshots = new FakeSnapshotService();
        var (svc, fetcher, jobs, _, _, _) = BuildFull(snapshots: snapshots);
        fetcher.Html[Root] = Page();

        var job = Job();
        await svc.ExecuteAsync(job);

        jobs.Completed.Should().Contain(job.Id);
        snapshots.JobIds.Should().ContainSingle().Which.Should().Be(job.Id);
    }

    // ---- GAP-33: the snapshot waits for the post-crawl analyses ----

    [Fact]
    public async Task Execute_PostCrawlRunScheduled_DefersSnapshotComparisonAndReportingToThatRun()
    {
        var snapshots = new FakeSnapshotService();
        var regression = new FakeRegressionEngine();
        var reporting = new FakeReporting();
        var postCrawl = new FakePostCrawl { HasRun = true };
        var (svc, fetcher, jobs, _, _, _) = BuildFull(snapshots: snapshots, postCrawl: postCrawl, regression: regression, reporting: reporting);
        fetcher.Html[Root] = Page();

        var job = Job();
        await svc.ExecuteAsync(job);

        jobs.Completed.Should().Contain(job.Id);
        postCrawl.Scheduled.Should().Equal(job.Id);
        snapshots.JobIds.Should().BeEmpty();
        regression.ComparedJobIds.Should().BeEmpty();  // GAP-37
        reporting.ProcessedWebsiteIds.Should().BeEmpty(); // GAP-37
    }

    [Theory]
    [InlineData(false)] // no modules selected
    [InlineData(true)]  // scheduling failed
    public async Task Execute_NoPostCrawlRun_RunsSnapshotComparisonAndReportingAtCompletion(bool schedulingThrows)
    {
        var snapshots = new FakeSnapshotService();
        var regression = new FakeRegressionEngine();
        var reporting = new FakeReporting();
        var postCrawl = new FakePostCrawl { HasRun = false, Throw = schedulingThrows };
        var (svc, fetcher, jobs, _, _, _) = BuildFull(snapshots: snapshots, postCrawl: postCrawl, regression: regression, reporting: reporting);
        fetcher.Html[Root] = Page();

        var job = Job();
        await svc.ExecuteAsync(job);

        jobs.Completed.Should().Contain(job.Id);
        snapshots.JobIds.Should().ContainSingle().Which.Should().Be(job.Id);
        regression.ComparedJobIds.Should().ContainSingle().Which.Should().Be(job.Id);   // GAP-37
        reporting.ProcessedWebsiteIds.Should().ContainSingle().Which.Should().Be(WebsiteId); // GAP-37
        // GAP-38: no module ran for this job, so none of their issues may be resolved.
        snapshots.FinishedModules.Should().ContainSingle().Which.Should().NotBeNull().And.BeEmpty();
        regression.FinishedModules.Should().ContainSingle().Which.Should().NotBeNull().And.BeEmpty();
    }

    /// <summary>GAP-33: reports whether the job has a post-crawl run, or fails to schedule one.</summary>
    private sealed class FakePostCrawl : SpocOrbit.Platform.Application.Ports.In.IPostCrawlAnalysisService
    {
        public bool HasRun;
        public bool Throw;
        public readonly List<Guid> Scheduled = new();

        public Task<bool> ScheduleAsync(Guid o, Guid w, Guid crawlJobId, CancellationToken ct = default)
        {
            Scheduled.Add(crawlJobId);
            return Throw ? throw new InvalidOperationException("scheduling failed") : Task.FromResult(HasRun);
        }

        public Task<int> ProcessNextAsync(CancellationToken ct = default) => Task.FromResult(0);
    }

    // ---- GAP-14: crawled pages are metered once per job ----

    [Fact]
    public async Task Execute_CompletedJob_RecordsCrawledPagesAgainstMonthlyLimit()
    {
        var entitlements = new FakePlanEntitlements(maxPagesPerWebsite: 50);
        var (svc, fetcher, jobs, _, _, _) = BuildFull(entitlements: entitlements);
        fetcher.Html[Root] = Page("/a");
        fetcher.Html[Root + "/a"] = Page();

        var job = Job(Run());
        await svc.ExecuteAsync(job);

        jobs.Completed.Should().Contain(job.Id);
        entitlements.PagesPerMonthUsed.Should().Be(jobs.PagesCrawled[job.Id]).And.BeGreaterThan(0);
    }

    [Fact]
    public async Task Execute_CompletionTransitionLostToAnotherRunner_RecordsNoPages()
    {
        var entitlements = new FakePlanEntitlements(maxPagesPerWebsite: 50);
        var (svc, fetcher, jobs, _, _, _) = BuildFull(entitlements: entitlements);
        jobs.TransitionResult = 0; // another runner already moved the job out of Running
        fetcher.Html[Root] = Page();

        await svc.ExecuteAsync(Job(Run()));

        entitlements.PagesPerMonthUsed.Should().Be(0);
    }

    // ---- GAP-15: lease ownership and shared host pacing ----

    [Fact]
    public async Task Execute_ResetFindsLeaseReclaimed_StopsWithoutCrawlingOrFinishing()
    {
        var (svc, fetcher, jobs, pages, runs, _) = BuildFull();
        runs.ResetResult = false; // another runner already owns the job
        fetcher.Html[Root] = Page("/a");

        var job = Job(Run());
        await svc.ExecuteAsync(job);

        fetcher.Requested.Should().BeEmpty();
        pages.Items.Should().BeEmpty();
        jobs.Completed.Should().BeEmpty();
        jobs.Failed.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_HeartbeatFindsLeaseReclaimed_StopsWithoutCompletingMeteringOrSnapshot()
    {
        var snapshots = new FakeSnapshotService();
        var entitlements = new FakePlanEntitlements(maxPagesPerWebsite: 50);
        var (svc, fetcher, jobs, _, runs, _) = BuildFull(snapshots: snapshots, entitlements: entitlements);
        runs.OwnedHeartbeats = 1; // the lease is reclaimed after the first renewal
        fetcher.Html[Root] = Page("/a");
        fetcher.Html[Root + "/a"] = Page();

        var job = Job(Run());
        await svc.ExecuteAsync(job);

        jobs.Completed.Should().BeEmpty();
        jobs.Failed.Should().BeEmpty();
        entitlements.PagesPerMonthUsed.Should().Be(0);
        snapshots.JobIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_SharedRateGate_ReservesSlotForEveryFetch()
    {
        var gate = new FakeHostRateGate();
        var (svc, fetcher, jobs, _, _, _) = BuildFull(gate: gate);
        fetcher.Html[Root] = Page("/a");
        fetcher.Html[Root + "/a"] = Page();

        var job = Job(Run());
        await svc.ExecuteAsync(job);

        jobs.Completed.Should().Contain(job.Id);
        gate.Hosts.Should().HaveCount(fetcher.Requested.Count).And.OnlyContain(h => h == "example.com");
    }

    [Fact]
    public async Task Execute_SharedRateGateFails_FallsBackToLocalPacingAndCompletes()
    {
        var gate = new FakeHostRateGate { Throw = true };
        var (svc, fetcher, jobs, _, _, _) = BuildFull(gate: gate);
        fetcher.Html[Root] = Page();

        var job = Job(Run());
        await svc.ExecuteAsync(job);

        jobs.Completed.Should().Contain(job.Id);
        fetcher.Requested.Should().NotBeEmpty();
    }

    private sealed class FakeSnapshotService : SpocOrbit.Platform.Application.Ports.In.IAuditSnapshotService
    {
        public readonly List<Guid> JobIds = new();
        /// <summary>GAP-38: the finished modules passed with each call.</summary>
        public readonly List<IReadOnlySet<string>?> FinishedModules = new();
        public Task CreateForCompletedJobAsync(Guid o, Guid w, Guid crawlJobId, CancellationToken ct = default, IReadOnlySet<string>? finishedModules = null)
        {
            JobIds.Add(crawlJobId);
            FinishedModules.Add(finishedModules);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Execute_CrawlsInternalPages_WithinDomain_AndCompletes()
    {
        var (svc, fetcher, jobs, pages) = Build();
        fetcher.Html[Root] = Page("/a", "https://other.com/x"); // external is ignored
        fetcher.Html["https://example.com/a"] = Page();

        var job = Job();
        await svc.ExecuteAsync(job);

        pages.Items.Select(p => p.Url).Should().BeEquivalentTo(new[] { Root + "/", "https://example.com/a" }); // GAP-13: the root keeps its slash
        jobs.Completed.Should().Contain(job.Id);
        jobs.PagesCrawled[job.Id].Should().Be(2);
        fetcher.Requested.Should().NotContain("https://other.com/x"); // domain allowlist enforced
    }

    [Fact]
    public async Task Execute_RespectsMaxPages()
    {
        var (svc, fetcher, _, pages) = Build(new CrawlerOptions { MaxPages = 2, MaxDepth = 5, Concurrency = 2 });
        fetcher.Html[Root] = Page("/a", "/b", "/c");
        fetcher.Html["https://example.com/a"] = Page();
        fetcher.Html["https://example.com/b"] = Page();
        fetcher.Html["https://example.com/c"] = Page();

        await svc.ExecuteAsync(Job());
        pages.Items.Should().HaveCount(2); // capped
    }

    [Fact]
    public async Task Execute_RespectsMaxDepth()
    {
        var (svc, fetcher, _, pages) = Build(new CrawlerOptions { MaxPages = 50, MaxDepth = 1, Concurrency = 2 });
        fetcher.Html[Root] = Page("/a");
        fetcher.Html["https://example.com/a"] = Page("/b"); // depth 2 must not be followed
        fetcher.Html["https://example.com/b"] = Page();

        await svc.ExecuteAsync(Job());
        pages.Items.Select(p => p.Url).Should().BeEquivalentTo(new[] { Root + "/", "https://example.com/a" }); // GAP-13: the root keeps its slash
    }

    [Fact]
    public async Task Execute_FailedPage_DoesNotCrashJob_RecordedFailed()
    {
        var (svc, fetcher, jobs, pages) = Build();
        fetcher.Html[Root] = Page("/ok", "/bad");
        fetcher.Html["https://example.com/ok"] = Page();
        fetcher.Errors["https://example.com/bad"] = "boom"; // this page fails

        var job = Job();
        await svc.ExecuteAsync(job);

        jobs.Completed.Should().Contain(job.Id); // job still completes
        pages.Items.Should().Contain(p => p.Url == "https://example.com/bad" && p.Status == CrawlPageStatus.Failed);
        pages.Items.Should().Contain(p => p.Url == "https://example.com/ok" && p.Status == CrawlPageStatus.Fetched);
    }

    // ---- DG-ON-002 ----

    [Fact]
    public async Task Execute_RobotsDisallow_IsSkippedWithReason_NotFailed_AndCountsAreConsistent()
    {
        var (svc, fetcher, _, pages, runs, text) = BuildFull();
        text.Responses["https://example.com/robots.txt"] = (200, "User-agent: *\nDisallow: /private");
        fetcher.Html[Root] = Page("/private", "/ok");
        fetcher.Html["https://example.com/ok"] = Page();

        await svc.ExecuteAsync(Job());

        pages.Items.Should().Contain(p => p.Url == "https://example.com/private" && p.Status == CrawlPageStatus.Skipped
                                          && p.SkippedReason == "Blocked by robots.txt.");
        fetcher.Requested.Should().NotContain("https://example.com/private");
        runs.Last!.Value.Should().Be((3, 0, 2, 1, 0)); // discovered, queued, crawled, skipped, failed
    }

    [Fact]
    public async Task Execute_AllSources_RecordDiscoverySourcePerPage()
    {
        var (svc, fetcher, _, pages, _, text) = BuildFull();
        text.Responses["https://example.com/sitemap.xml"] =
            (200, "<urlset><url><loc>https://example.com/from-sitemap</loc></url></urlset>");
        fetcher.Html[Root] = Page();
        fetcher.Html["https://example.com/seed"] = Page();
        fetcher.Html["https://example.com/from-sitemap"] = Page();

        await svc.ExecuteAsync(Job(Run(homepage: true, sitemap: true, seeds: true, "https://example.com/seed")));

        pages.Items.Single(p => p.Url.TrimEnd('/') == Root).DiscoverySource.Should().Be("Homepage");
        pages.Items.Single(p => p.Url == "https://example.com/seed").DiscoverySource.Should().Be("SeedURL");
        pages.Items.Single(p => p.Url == "https://example.com/from-sitemap").DiscoverySource.Should().Be("Sitemap");
    }

    [Fact]
    public async Task Execute_DisabledSources_AreNotProcessed()
    {
        var (svc, fetcher, _, pages, _, text) = BuildFull();
        text.Responses["https://example.com/sitemap.xml"] =
            (200, "<urlset><url><loc>https://example.com/from-sitemap</loc></url></urlset>");
        fetcher.Html["https://example.com/seed"] = Page();

        await svc.ExecuteAsync(Job(Run(homepage: false, sitemap: false, seeds: true, "https://example.com/seed")));

        pages.Items.Select(p => p.Url).Should().Equal("https://example.com/seed");
        text.Requested.Should().NotContain("https://example.com/sitemap.xml");
    }

    [Fact]
    public async Task Execute_CancelledMidRun_StopsProcessing_AndDoesNotComplete()
    {
        var (svc, fetcher, jobs, pages, runs, _) = BuildFull();
        runs.RunningPolls = 1; // the first URL is processed, every later status poll reports Cancelled
        fetcher.Html[Root] = Page("/a", "/b", "/c");

        var job = Job();
        await svc.ExecuteAsync(job);

        pages.Items.Should().ContainSingle(); // only the homepage; queued URLs were never processed
        jobs.Completed.Should().NotContain(job.Id);
        jobs.Failed.Should().NotContain(job.Id);
    }

    [Fact]
    public async Task Execute_TransientTimeout_IsRetried_ThenSucceeds()
    {
        var (svc, fetcher, _, pages, _, _) = BuildFull();
        fetcher.Scripted[Root] = new Queue<FetchedPage>(new[]
        {
            new FetchedPage(Root, null, null, "Timed out.", ErrorKind: FetchErrorKind.Timeout),
            new FetchedPage(Root, 200, Page(), null)
        });

        await svc.ExecuteAsync(Job());

        fetcher.Requested.Count(u => u == "https://example.com/").Should().Be(2);
        pages.Items.Should().ContainSingle(p => p.Status == CrawlPageStatus.Fetched);
    }

    // ---- DG-ON-017: crawl settings scope and retry options ----

    [Fact]
    public async Task Execute_IncludeAndExcludePatterns_OnlyMatchingLinksAreCrawled()
    {
        var (svc, fetcher, _, pages) = Build();
        fetcher.Html[Root] = Page("/blog/a", "/blog/private-1", "/docs/b");
        fetcher.Html["https://example.com/blog/a"] = Page();
        fetcher.Html["https://example.com/blog/private-1"] = Page();
        fetcher.Html["https://example.com/docs/b"] = Page();

        await svc.ExecuteAsync(Job(Run() with { IncludePatterns = new[] { "/blog/*" }, ExcludePatterns = new[] { "/blog/private*" } }));

        pages.Items.Select(p => p.Url).Should().BeEquivalentTo(new[] { Root + "/", "https://example.com/blog/a" }); // GAP-13: the root keeps its slash
        fetcher.Requested.Should().NotContain(u => u.Contains("/docs/") || u.Contains("private"));
    }

    [Fact]
    public async Task Execute_JobRetrySettingZero_TransientFailureIsNotRetried()
    {
        var (svc, fetcher, _, pages, _, _) = BuildFull();
        fetcher.Scripted[Root] = new Queue<FetchedPage>(new[]
        {
            new FetchedPage(Root, null, null, "Timed out.", ErrorKind: FetchErrorKind.Timeout),
            new FetchedPage(Root, 200, Page(), null)
        });

        await svc.ExecuteAsync(Job(Run() with { MaxRetries = 0 }));

        fetcher.Requested.Count(u => u == "https://example.com/").Should().Be(1);
        pages.Items.Should().ContainSingle(p => p.Status == CrawlPageStatus.Failed);
    }

    [Fact]
    public async Task Execute_SecurityBlock_IsSkipped_NotRetried_NotFailed()
    {
        var (svc, fetcher, _, pages, runs, _) = BuildFull();
        fetcher.Scripted[Root] = new Queue<FetchedPage>(new[]
        {
            new FetchedPage(Root, null, null, "Blocked by network security policy.", ErrorKind: FetchErrorKind.Blocked)
        });

        await svc.ExecuteAsync(Job());

        fetcher.Requested.Count(u => u == "https://example.com/").Should().Be(1);
        pages.Items.Should().ContainSingle(p => p.Status == CrawlPageStatus.Skipped && p.SkippedReason == "Blocked by network security policy.");
        runs.Last!.Value.Failed.Should().Be(0);
    }

    [Fact]
    public async Task Execute_OversizeResponse_IsSkippedWithReason()
    {
        var (svc, fetcher, _, pages, _, _) = BuildFull();
        fetcher.Scripted[Root] = new Queue<FetchedPage>(new[] { new FetchedPage(Root, 200, null, null, Truncated: true) });

        await svc.ExecuteAsync(Job());

        pages.Items.Should().ContainSingle(p => p.Status == CrawlPageStatus.Skipped && p.SkippedReason == "Response exceeds the size limit.");
    }

    // ---- DG-CRAWL-XXX: crawl count accuracy and plan page limit ----

    [Fact]
    public async Task Execute_SamePagesFromSitemapLinksAndUrlVariants_EachUniquePageFetchedAndCountedOnce()
    {
        // 8 unique pages; the plan allowance (from the entitlement fake, not code) is exactly 8.
        var (svc, fetcher, jobs, pages, runs, text) = BuildFull(entitlements: new FakePlanEntitlements(maxPagesPerWebsite: 8));
        var paths = Enumerable.Range(1, 7).Select(i => $"/p{i}").ToArray();
        text.Responses["https://example.com/sitemap.xml"] = (200,
            "<urlset>" + string.Concat(paths.Select(p => $"<url><loc>https://example.com{p}</loc></url>")) + "</urlset>");
        // Every page links to every page again through equivalent variants: http, www, trailing slash, fragment, port, host case.
        var variants = paths.SelectMany(p => new[] { p, $"http://example.com{p}", $"https://www.example.com{p}/", $"{p}#top",
            $"https://example.com:443{p}", $"https://EXAMPLE.com{p}" }).ToArray();
        fetcher.Html[Root] = fetcher.Html[Root + "/"] = Page(variants);
        foreach (var p in paths)
        {
            fetcher.Html["https://example.com" + p] = Page(variants);
        }

        var job = Job(Run(homepage: true, sitemap: true));
        await svc.ExecuteAsync(job);

        jobs.PagesCrawled[job.Id].Should().Be(8);
        pages.Items.Should().HaveCount(8);
        fetcher.Requested.Should().OnlyHaveUniqueItems();
        runs.Last!.Value.Discovered.Should().Be(8);
        runs.LastMetrics!.Duplicates.Should().Be(runs.LastMetrics.UrlsFound - 8);
        runs.LastMetrics.LimitReached.Should().BeFalse();
        runs.LastMetrics.SkippedByLimit.Should().Be(0);
        runs.LastMetrics.StopReason.Should().Be("Completed");
    }

    [Fact]
    public async Task Execute_MoreUniquePagesThanPlanLimit_FetchesAtMostLimit_SkipsRestByLimit_AndCompletes()
    {
        // The job snapshot allows 50, the current plan allows 3: the run uses the plan limit, with parallel fetches.
        var (svc, fetcher, jobs, pages, runs, _) = BuildFull(entitlements: new FakePlanEntitlements(maxPagesPerWebsite: 3));
        var links = Enumerable.Range(1, 10).Select(i => $"/p{i}").ToArray();
        fetcher.Html[Root] = fetcher.Html[Root + "/"] = Page(links);
        foreach (var l in links)
        {
            fetcher.Html["https://example.com" + l] = Page();
        }

        var job = Job(Run() with { MaxConcurrency = 4 });
        await svc.ExecuteAsync(job);

        fetcher.Requested.Should().HaveCount(3);
        pages.Items.Should().HaveCount(3);
        jobs.PagesCrawled[job.Id].Should().Be(3);
        runs.Last!.Value.Discovered.Should().Be(11);
        runs.LastMetrics!.SkippedByLimit.Should().Be(8);
        runs.LastMetrics.PageLimit.Should().Be(3);
        runs.LastMetrics.LimitReached.Should().BeTrue();
        runs.LastMetrics.StopReason.Should().Be("PageLimitReached");
        jobs.Completed.Should().Contain(job.Id);   // a limit stop is a normal completion
        jobs.Errors[job.Id].Should().BeNull();       // ...never a technical failure
    }

    [Fact]
    public async Task Execute_PagesPerWebsiteRowMissing_DoesNotRunUnlimited_CapsAtOnePageAsPlanLimit()
    {
        // GAP-03: the plan lost its max_pages_per_website row after the job was created; the runner fails closed.
        var (svc, fetcher, _, _, runs, _) = BuildFull(entitlements: new FakePlanEntitlements { PagesPerWebsiteEnabled = false });
        var links = Enumerable.Range(1, 10).Select(i => $"/p{i}").ToArray();
        fetcher.Html[Root] = fetcher.Html[Root + "/"] = Page(links);

        await svc.ExecuteAsync(Job(Run()));

        fetcher.Requested.Should().HaveCount(1);
        runs.LastMetrics!.StopReason.Should().Be("PageLimitReached");
    }

    [Fact]
    public async Task Execute_SettingsCapBelowPlanAllowance_IsReportedAsConfiguredLimit_NotPlanLimit()
    {
        // The crawl settings cap the run at 3 while the plan allows 2,000: reaching 3 is not the plan's limit.
        var (svc, fetcher, _, _, runs, _) = BuildFull(entitlements: new FakePlanEntitlements(maxPagesPerWebsite: 2000));
        var links = Enumerable.Range(1, 10).Select(i => $"/p{i}").ToArray();
        fetcher.Html[Root] = fetcher.Html[Root + "/"] = Page(links);

        await svc.ExecuteAsync(Job(Run() with { MaxPages = 3 }));

        fetcher.Requested.Should().HaveCount(3);
        runs.LastMetrics!.PageLimit.Should().Be(3);
        runs.LastMetrics.LimitReached.Should().BeTrue();
        runs.LastMetrics.StopReason.Should().Be("ConfiguredLimitReached");
    }

    [Fact]
    public async Task Execute_RedirectToAnotherDiscoveredPage_IsCountedOnceAsDuplicate()
    {
        var (svc, fetcher, jobs, pages, runs, _) = BuildFull();
        fetcher.Html[Root] = fetcher.Html[Root + "/"] = Page("/old", "/new");
        fetcher.Scripted["https://example.com/old"] = new Queue<FetchedPage>(new[]
        {
            new FetchedPage("https://example.com/new", 200, Page(), null) // /old redirects to /new
        });
        fetcher.Html["https://example.com/new"] = Page();

        var job = Job();
        await svc.ExecuteAsync(job);

        jobs.PagesCrawled[job.Id].Should().Be(2); // homepage + the one destination page
        pages.Items.Should().HaveCount(2);
        runs.Last!.Value.Discovered.Should().Be(2);
        runs.LastMetrics!.Duplicates.Should().Be(1);
    }

    [Fact]
    public async Task Execute_RobotsSkip_DoesNotConsumePlanAllowance()
    {
        var (svc, fetcher, _, pages, runs, text) = BuildFull(entitlements: new FakePlanEntitlements(maxPagesPerWebsite: 2));
        text.Responses["https://example.com/robots.txt"] = (200, "User-agent: *\nDisallow: /private");
        fetcher.Html[Root] = fetcher.Html[Root + "/"] = Page("/private", "/ok");
        fetcher.Html["https://example.com/ok"] = Page();

        await svc.ExecuteAsync(Job());

        pages.Items.Should().Contain(p => p.Url == "https://example.com/ok" && p.Status == CrawlPageStatus.Fetched);
        runs.Last!.Value.Should().Be((3, 0, 2, 1, 0)); // discovered, queued, crawled, skipped, failed
        runs.LastMetrics!.SkippedByLimit.Should().Be(0);
        runs.LastMetrics.LimitReached.Should().BeFalse();
    }

    // ---- fakes ----
    private sealed class SysClock : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }

    private sealed class FakeFetcher : IPageFetcher
    {
        public readonly Dictionary<string, string> Html = new();
        public readonly Dictionary<string, string> Errors = new();
        public readonly List<string> Requested = new();
        /// <summary>DG-ON-002: queued per-URL responses returned before the Html/Errors lookups (used for retry and security cases).</summary>
        public readonly Dictionary<string, Queue<FetchedPage>> Scripted = new();
        public Task<FetchedPage> FetchAsync(string url, CancellationToken ct = default)
        {
            lock (Requested) Requested.Add(url);
            var key = Scripted.Keys.FirstOrDefault(k => k.TrimEnd('/') == url.TrimEnd('/'));
            if (key is not null && Scripted[key].Count > 0) return Task.FromResult(Scripted[key].Dequeue());
            if (Find(Errors, url) is { } err) return Task.FromResult(new FetchedPage(url, 500, null, err));
            if (Find(Html, url) is { } html) return Task.FromResult(new FetchedPage(url, 200, html, null));
            return Task.FromResult(new FetchedPage(url, 404, null, null));
        }

        /// <summary>GAP-13: slash-tolerant lookup like <see cref="Scripted"/>; the normalizer fetches the bare root as <c>https://example.com/</c> (DG-CRAWL-XXX).</summary>
        private static string? Find(Dictionary<string, string> map, string url) =>
            map.FirstOrDefault(kv => kv.Key.TrimEnd('/') == url.TrimEnd('/')).Value;
    }

    private sealed class FakeSeo : SpocOrbit.Platform.Application.Ports.In.ISeoScanner
    {
        public Task ScanPageAsync(Guid o, Guid w, Guid? j, SpocOrbit.Platform.Application.Models.Seo.SeoPageContext p, CancellationToken ct = default) => Task.CompletedTask;
        public Task ScanSiteAsync(Guid o, Guid w, Guid? j, Uri root, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeA11y : SpocOrbit.Platform.Application.Ports.In.IAccessibilityScanner
    {
        public readonly List<string> Scanned = new();
        public Task ScanPageAsync(Guid o, Guid w, Guid? j, string url, Guid? crawlPageId = null, int depth = 0, CancellationToken ct = default)
        {
            lock (Scanned) Scanned.Add(url);
            return Task.CompletedTask;
        }

        public Task RecordSkippedAsync(Guid crawlPageId, string status, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeRegressionEngine : SpocOrbit.Platform.Application.Ports.In.IRegressionEngine
    {
        public readonly List<Guid> ComparedJobIds = new();
        /// <summary>GAP-38: the finished modules passed with each call.</summary>
        public readonly List<IReadOnlySet<string>?> FinishedModules = new();
        public Task RunComparisonAsync(Guid o, Guid w, Guid crawlJobId, CancellationToken ct = default, IReadOnlySet<string>? finishedModules = null)
        {
            lock (ComparedJobIds)
            {
                ComparedJobIds.Add(crawlJobId);
                FinishedModules.Add(finishedModules);
            }
            return Task.CompletedTask;
        }
        public Task<SpocOrbit.Platform.Application.Models.Monitoring.ComparisonSummaryDto?> GetLatestAsync(Guid o, Guid w, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<SpocOrbit.Platform.Application.Models.Monitoring.ComparisonSummaryDto>> GetHistoryAsync(Guid o, Guid w, int limit, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<SpocOrbit.Platform.Application.Models.Monitoring.ComparisonDetailDto> GetDetailAsync(Guid o, Guid w, Guid comparisonId, string? c, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeReporting : SpocOrbit.Platform.Application.Ports.In.IReportingService
    {
        public readonly List<Guid> ProcessedWebsiteIds = new();
        public Task ProcessComparisonAsync(Guid o, Guid websiteId, CancellationToken ct = default)
        {
            lock (ProcessedWebsiteIds) ProcessedWebsiteIds.Add(websiteId);
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<SpocOrbit.Platform.Application.Models.Notifications.WeeklyReportDto>> GetReportsAsync(Guid o, Guid w, int limit, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<SpocOrbit.Platform.Application.Models.Notifications.WeeklyReportDto> GetReportAsync(Guid o, Guid reportId, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<SpocOrbit.Platform.Application.Models.Notifications.DeliveryStatusDto>> GetDeliveryStatusAsync(Guid o, Guid reportId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeResolver : SpocOrbit.Platform.Application.Ports.Out.IPageFetcherResolver
    {
        private readonly IPageFetcher _f;
        public FakeResolver(IPageFetcher f) => _f = f;
        public IPageFetcher Resolve(SpocOrbit.Platform.Domain.Enum.WebsiteRenderMode mode) => _f;
    }

    private sealed class FakeWebsites : IWebsiteRepository
    {
        public Task<WebsiteRow?> GetAsync(Guid org, Guid id, CancellationToken ct = default)
            => Task.FromResult<WebsiteRow?>(new WebsiteRow { Id = id, OrganizationId = org, Name = "S", Url = Root,
                Status = 0, VerificationStatus = (int)WebsiteVerificationStatus.Verified });
        public Task AddAsync(Website w, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid o, bool a, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<WebsiteRow>>(System.Array.Empty<WebsiteRow>());
        public Task<bool> UrlExistsAsync(Guid o, string u, Guid? e, CancellationToken ct = default) => Task.FromResult(false);
        public Task UpdateAsync(Guid o, Guid i, string n, string u, int s, int v, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateVerificationStatusAsync(Guid o, Guid i, int v, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateRenderModeAsync(Guid o, Guid i, int r, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> CountActiveAsync(Guid o, CancellationToken ct = default) => Task.FromResult(0);
        public Task DeleteAsync(Guid o, Guid i, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeJobs : ICrawlJobRepository
    {
        public readonly List<Guid> Completed = new();
        public readonly List<Guid> Failed = new();
        public readonly Dictionary<Guid, int> PagesCrawled = new();
        public readonly Dictionary<Guid, string?> Errors = new();
        /// <summary>GAP-14: rows affected by a transition; 0 simulates losing the race to another runner.</summary>
        public int TransitionResult = 1;
        public Task<int> TransitionStatusAsync(Guid jobId, int from, int to, DateTimeOffset? s, DateTimeOffset? c, string? e, Guid? leaseOwner, CancellationToken ct = default)
        {
            Errors[jobId] = e;
            if (to == (int)CrawlJobStatus.Completed) Completed.Add(jobId);
            if (to == (int)CrawlJobStatus.Failed) Failed.Add(jobId);
            return Task.FromResult(TransitionResult);
        }
        public Task SetPagesCrawledAsync(Guid jobId, int pages, Guid? leaseOwner, CancellationToken ct = default) { PagesCrawled[jobId] = pages; return Task.CompletedTask; }
        public Task AddAsync(CrawlJob job, CancellationToken ct = default) => Task.CompletedTask;
        public Task<CrawlJobRow?> GetAsync(Guid o, Guid j, CancellationToken ct = default) => Task.FromResult<CrawlJobRow?>(null);
        public Task<CrawlJobRow?> GetByIdempotencyKeyAsync(Guid w, string k, CancellationToken ct = default) => Task.FromResult<CrawlJobRow?>(null);
        public Task<CrawlJobRow?> GetActiveByWebsiteAsync(Guid w, CancellationToken ct = default) => Task.FromResult<CrawlJobRow?>(null);
        public Task<CrawlJobRow?> GetLatestByWebsiteAsync(Guid o, Guid w, CancellationToken ct = default) => Task.FromResult<CrawlJobRow?>(null);
        public Task<CrawlJobRow?> GetLatestCompletedByWebsiteAsync(Guid o, Guid w, CancellationToken ct = default) => Task.FromResult<CrawlJobRow?>(null);
        public Task<IReadOnlyList<CrawlJobRow>> ListByWebsiteAsync(Guid o, Guid w, int l, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CrawlJobRow>>(System.Array.Empty<CrawlJobRow>());
        public Task<CrawlJobRow?> ClaimNextPendingAsync(DateTimeOffset s, int leaseSeconds, int staleMinutes, CancellationToken ct = default) => Task.FromResult<CrawlJobRow?>(null);
    }

    private sealed class FakePages : ICrawlPageRepository
    {
        public readonly List<CrawlPage> Items = new();
        /// <summary>DG-CRAWL-XXX: mirrors ux_crawl_pages_job_urlkey — a second row for the same page in one job is rejected.</summary>
        public Task<bool> AddAsync(CrawlPage page, Guid? leaseOwner, CancellationToken ct = default)
        {
            lock (Items)
            {
                if (page.UrlKey is not null && Items.Any(p => p.CrawlJobId == page.CrawlJobId && p.UrlKey is not null && p.UrlKey.SequenceEqual(page.UrlKey)))
                {
                    return Task.FromResult(false);
                }
                Items.Add(page);
                return Task.FromResult(true);
            }
        }
        public Task<int> CountByJobAsync(Guid j, CancellationToken ct = default) => Task.FromResult(Items.Count);
    }
}
