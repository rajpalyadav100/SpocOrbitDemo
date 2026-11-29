using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for DG-CRAWL-001 crawl service using in-memory fakes (no DB).
/// Migration and repository-integration behaviour are covered by integration tests (SQL Server).
/// </summary>
public sealed class CrawlServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();

    private static (CrawlService svc, FakeJobs jobs, FakeSchedules sched, FakeWebsites web, FakeVerification verif, Guid siteId)
        Build(bool verified = true, FakeCrawlConfigRepo? configs = null, long? planMaxPages = null, FakePlanEntitlements? entitlements = null)
    {
        var jobs = new FakeJobs();
        var sched = new FakeSchedules();
        var web = new FakeWebsites();
        var siteId = web.Seed(Org);
        var verif = new FakeVerification(verified);
        var clock = new FixedClock(new DateTimeOffset(2026, 8, 22, 0, 0, 0, TimeSpan.Zero));
        return (new CrawlService(jobs, sched, web, verif, clock, configs ?? new FakeCrawlConfigRepo(),
            entitlements ?? new FakePlanEntitlements(planMaxPages), new CrawlerOptions()), jobs, sched, web, verif, siteId);
    }

    // ---- BILL-XXX: monthly_scans quota ----

    [Fact]
    public async Task CreateJob_UnderMonthlyScanLimit_CreatesJobAndRecordsOneScan()
    {
        var entitlements = new FakePlanEntitlements { MonthlyScansLimit = 4 };
        var (svc, jobs, _, _, _, siteId) = Build(entitlements: entitlements);

        await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));

        jobs.Items.Should().ContainSingle();
        entitlements.MonthlyScansUsed.Should().Be(1);
    }

    [Fact]
    public async Task CreateJob_MonthlyScanLimitReached_ThrowsEntitlementAndCreatesNothing()
    {
        var entitlements = new FakePlanEntitlements { MonthlyScansLimit = 0 };
        var (svc, jobs, _, _, _, siteId) = Build(entitlements: entitlements);

        await svc.Invoking(s => s.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null)))
            .Should().ThrowAsync<EntitlementException>();
        jobs.Items.Should().BeEmpty();
    }

    // ---- GAP-14: crawled pages per month and missing page-limit row ----

    [Fact]
    public async Task CreateJob_MonthlyPagesLeftBelowPlanLimit_CapsJobPageBudgetAtRemaining()
    {
        var configs = new FakeCrawlConfigRepo();
        var entitlements = new FakePlanEntitlements(maxPagesPerWebsite: 100) { PagesPerMonthLimit = 50, PagesPerMonthUsed = 40 };
        var (svc, jobs, _, _, _, siteId) = Build(configs: configs, entitlements: entitlements);
        configs.Seed(Org, siteId, c => c.MaxPages = 100);

        await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));

        CrawlRunOptions.TryParse(jobs.Items.Single().OptionsJson)!.MaxPages.Should().Be(10);
    }

    [Fact]
    public async Task CreateJob_MonthlyPagesUsedUp_ThrowsEntitlementAndCreatesNothing()
    {
        var entitlements = new FakePlanEntitlements(maxPagesPerWebsite: 100) { PagesPerMonthLimit = 50, PagesPerMonthUsed = 50 };
        var (svc, jobs, _, _, _, siteId) = Build(entitlements: entitlements);

        await svc.Invoking(s => s.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null)))
            .Should().ThrowAsync<EntitlementException>();
        jobs.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateJob_PagesPerWebsiteRowMissing_ThrowsEntitlementInsteadOfUnlimited()
    {
        var entitlements = new FakePlanEntitlements { PagesPerWebsiteEnabled = false };
        var (svc, jobs, _, _, _, siteId) = Build(entitlements: entitlements);

        await svc.Invoking(s => s.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null)))
            .Should().ThrowAsync<EntitlementException>();
        jobs.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateJob_VerifiedSite_CreatesPending()
    {
        var (svc, jobs, _, _, _, siteId) = Build();
        var dto = await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));
        dto.Status.Should().Be("Pending");
        jobs.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task CreateJob_UnverifiedSite_Forbidden()
    {
        var (svc, _, _, _, _, siteId) = Build(verified: false);
        await svc.Invoking(s => s.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null)))
            .Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task CreateJob_DuplicateActive_ReturnsExisting()
    {
        var (svc, jobs, _, _, _, siteId) = Build();
        var first = await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));
        var second = await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));
        second.Id.Should().Be(first.Id);              // no duplicate
        jobs.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task CreateJob_SameIdempotencyKey_ReturnsExisting()
    {
        var (svc, jobs, _, _, _, siteId) = Build();
        var first = await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput("abc"));
        // complete the first so it's not "active", then re-post with same key.
        await svc.TransitionAsync(Org, first.Id, CrawlJobStatus.Running);
        await svc.TransitionAsync(Org, first.Id, CrawlJobStatus.Completed);
        var second = await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput("abc"));
        second.Id.Should().Be(first.Id);
        jobs.Items.Should().ContainSingle();
    }

    // ---- DG-ON-002: run options snapshot ----

    [Fact]
    public async Task CreateJob_SnapshotsSavedConfiguration_IntoRunOptions()
    {
        var configs = new FakeCrawlConfigRepo();
        var (svc, jobs, _, _, _, siteId) = Build(configs: configs);
        var saved = configs.Seed(Org, siteId, c => { c.MaxPages = 120; c.SeedUrlsJson = "[\"https://s.com/products\"]"; });

        await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));

        var job = jobs.Items.Single();
        job.AuditConfigurationId.Should().Be(saved.Id);
        var options = CrawlRunOptions.TryParse(job.OptionsJson)!;
        options.MaxPages.Should().Be(120);
        options.SeedUrls.Should().Equal("https://s.com/products");
        job.CrawlSourceSummary.Should().Contain("Homepage").And.Contain("Sitemap");
    }

    [Fact]
    public async Task CreateJob_PlanLimitCapsConfiguredMaxPages()
    {
        var configs = new FakeCrawlConfigRepo();
        var (svc, jobs, _, _, _, siteId) = Build(configs: configs, planMaxPages: 25);
        configs.Seed(Org, siteId, c => c.MaxPages = 500);

        await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));

        CrawlRunOptions.TryParse(jobs.Items.Single().OptionsJson)!.MaxPages.Should().Be(25);
    }

    [Fact]
    public async Task CreateJob_SavedConfigurationWithOldRuleSet_StampsTheCurrentRuleSetVersion()
    {
        // GAP-05: saved settings pinned the rule set they were saved with; a new audit must carry the current one.
        var configs = new FakeCrawlConfigRepo();
        var (svc, jobs, _, _, _, siteId) = Build(configs: configs);
        configs.Seed(Org, siteId, c => c.RuleSetVersion = "1.0.0");

        await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));

        jobs.Items.Single().RuleSetVersion.Should().Be(new CrawlerOptions().RuleSetVersion).And.NotBe("1.0.0");
    }

    [Fact]
    public async Task CreateJob_ConfigurationOfAnotherTenant_NotFound()
    {
        var configs = new FakeCrawlConfigRepo();
        var (svc, _, _, _, _, siteId) = Build(configs: configs);
        var foreign = configs.Seed(Guid.NewGuid(), Guid.NewGuid());

        await svc.Invoking(s => s.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null, null, foreign.Id)))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task CreateJob_SeedUrlOutsideWebsiteDomain_Rejected()
    {
        var (svc, jobs, _, _, _, siteId) = Build();

        await svc.Invoking(s => s.CreateJobAsync(Org, siteId,
                new CreateCrawlJobInput(null, null, null, null, new[] { "https://evil.example.net/x" })))
            .Should().ThrowAsync<ValidationException>();
        jobs.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Transition_InvalidMove_Throws()
    {
        var (svc, _, _, _, _, siteId) = Build();
        var job = await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));
        // Pending -> Completed is invalid (must Run first).
        await svc.Invoking(s => s.TransitionAsync(Org, job.Id, CrawlJobStatus.Completed))
            .Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Cancel_PendingJob_Cancelled()
    {
        var (svc, _, _, _, _, siteId) = Build();
        var job = await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));
        var cancelled = await svc.CancelJobAsync(Org, job.Id);
        cancelled.Status.Should().Be("Cancelled");
    }

    [Fact]
    public async Task Transition_OtherTenant_NotFound()
    {
        var (svc, _, _, _, _, siteId) = Build();
        var job = await svc.CreateJobAsync(Org, siteId, new CreateCrawlJobInput(null));
        await svc.Invoking(s => s.TransitionAsync(Guid.NewGuid(), job.Id, CrawlJobStatus.Running))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task SetSchedule_Daily_ComputesNextRun()
    {
        var (svc, _, _, _, _, siteId) = Build();
        var schedule = await svc.SetScheduleAsync(Org, siteId, new SetScheduleInput("Daily"));
        schedule.Frequency.Should().Be("Daily");
        schedule.Enabled.Should().BeTrue();
        schedule.NextRunAt.Should().Be(new DateTimeOffset(2026, 8, 23, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task SetSchedule_InvalidFrequency_Throws()
    {
        var (svc, _, _, _, _, siteId) = Build();
        await svc.Invoking(s => s.SetScheduleAsync(Org, siteId, new SetScheduleInput("Hourly")))
            .Should().ThrowAsync<ValidationException>();
    }

    // ---- fakes ----

    private sealed class FixedClock : IClock
    {
        public FixedClock(DateTimeOffset now) => UtcNow = now;
        public DateTimeOffset UtcNow { get; }
    }

    private sealed class FakeVerification : IWebsiteVerificationService
    {
        private readonly bool _verified;
        public FakeVerification(bool verified) => _verified = verified;
        public Task EnsureVerifiedAsync(Guid org, Guid websiteId, CancellationToken ct = default)
            => _verified ? Task.CompletedTask : throw new ForbiddenException("not verified");
        public Task<VerificationChallenge> IssueTokenAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<VerificationStatusDto> GetStatusAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<VerificationStatusDto> VerifyAsync(Guid o, Guid w, Guid? a, CancellationToken ct = default) => throw new NotImplementedException();
        public Task RevokeAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotImplementedException();
    }

    private sealed class FakeWebsites : IWebsiteRepository
    {
        private readonly Dictionary<Guid, WebsiteRow> _rows = new();
        public Guid Seed(Guid org)
        {
            var id = Guid.NewGuid();
            _rows[id] = new WebsiteRow { Id = id, OrganizationId = org, Name = "S", Url = "https://s.com",
                Status = 0, VerificationStatus = (int)WebsiteVerificationStatus.Verified,
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
            return id;
        }
        public Task<WebsiteRow?> GetAsync(Guid org, Guid id, CancellationToken ct = default)
            => Task.FromResult(_rows.TryGetValue(id, out var r) && r.OrganizationId == org ? r : null);
        public Task AddAsync(Website website, CancellationToken ct = default) => Task.CompletedTask;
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
        public readonly List<CrawlJobRow> Items = new();

        public Task AddAsync(CrawlJob job, CancellationToken ct = default)
        {
            Items.Add(new CrawlJobRow { Id = job.Id, WebsiteId = job.WebsiteId, OrganizationId = job.OrganizationId,
                Status = (int)job.Status, IdempotencyKey = job.IdempotencyKey, RequestedAt = job.RequestedAt,
                AuditConfigurationId = job.AuditConfigurationId, OptionsJson = job.OptionsJson,
                CrawlSourceSummary = job.CrawlSourceSummary, RuleSetVersion = job.RuleSetVersion });
            return Task.CompletedTask;
        }
        public Task<CrawlJobRow?> GetAsync(Guid org, Guid id, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(j => j.OrganizationId == org && j.Id == id));
        public Task<CrawlJobRow?> GetByIdempotencyKeyAsync(Guid websiteId, string key, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(j => j.WebsiteId == websiteId && j.IdempotencyKey == key));
        public Task<CrawlJobRow?> GetActiveByWebsiteAsync(Guid websiteId, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(j => j.WebsiteId == websiteId && (j.Status == 0 || j.Status == 1)));
        public Task<CrawlJobRow?> GetLatestByWebsiteAsync(Guid org, Guid websiteId, CancellationToken ct = default)
            => Task.FromResult(Items.Where(j => j.OrganizationId == org && j.WebsiteId == websiteId).OrderByDescending(j => j.RequestedAt).FirstOrDefault());
        public Task<CrawlJobRow?> GetLatestCompletedByWebsiteAsync(Guid org, Guid websiteId, CancellationToken ct = default)
            => Task.FromResult(Items.Where(j => j.OrganizationId == org && j.WebsiteId == websiteId && j.Status == 2).OrderByDescending(j => j.CompletedAt).FirstOrDefault());
        public Task<IReadOnlyList<CrawlJobRow>> ListByWebsiteAsync(Guid org, Guid websiteId, int limit, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<CrawlJobRow>>(Items.Where(j => j.OrganizationId == org && j.WebsiteId == websiteId).ToList());
        public Task<int> TransitionStatusAsync(Guid jobId, int expectedFrom, int to, DateTimeOffset? startedAt, DateTimeOffset? completedAt, string? error, Guid? leaseOwner, CancellationToken ct = default)
        {
            var j = Items.FirstOrDefault(x => x.Id == jobId && x.Status == expectedFrom);
            if (j is null) return Task.FromResult(0);
            j.Status = to;
            if (startedAt is not null) j.StartedAt = startedAt;
            if (completedAt is not null) j.CompletedAt = completedAt;
            return Task.FromResult(1);
        }
        public Task<CrawlJobRow?> ClaimNextPendingAsync(DateTimeOffset startedAt, int leaseSeconds, int staleMinutes, CancellationToken ct = default)
        {
            var j = Items.FirstOrDefault(x => x.Status == 0);
            if (j is null) return Task.FromResult<CrawlJobRow?>(null);
            j.Status = 1;
            j.StartedAt = startedAt;
            return Task.FromResult<CrawlJobRow?>(j);
        }
        public Task SetPagesCrawledAsync(Guid jobId, int pagesCrawled, Guid? leaseOwner, CancellationToken ct = default)
        {
            var j = Items.FirstOrDefault(x => x.Id == jobId);
            if (j is not null) j.PagesCrawled = pagesCrawled;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeSchedules : ICrawlScheduleRepository
    {
        private readonly Dictionary<Guid, CrawlScheduleRow> _rows = new();
        public Task<CrawlScheduleRow?> GetByWebsiteAsync(Guid websiteId, CancellationToken ct = default)
            => Task.FromResult(_rows.TryGetValue(websiteId, out var r) ? r : null);
        public Task UpsertAsync(CrawlSchedule s, CancellationToken ct = default)
        {
            _rows[s.WebsiteId] = new CrawlScheduleRow { Id = s.Id, WebsiteId = s.WebsiteId, OrganizationId = s.OrganizationId,
                Frequency = (int)s.Frequency, Enabled = s.Enabled, NextRunAt = s.NextRunAt, LastRunAt = s.LastRunAt };
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<CrawlScheduleRow>> ListDueAsync(DateTimeOffset now, int limit, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<CrawlScheduleRow>>(
                _rows.Values.Where(r => r.Enabled && r.NextRunAt <= now).Take(limit).ToList());
        public Task<int> TryClaimDueAsync(Guid scheduleId, DateTimeOffset observedNextRun, DateTimeOffset newNextRun,
            DateTimeOffset lastRun, CancellationToken ct = default)
        {
            var r = _rows.Values.FirstOrDefault(x => x.Id == scheduleId);
            if (r is null || r.NextRunAt != observedNextRun) return Task.FromResult(0);
            r.NextRunAt = newNextRun;
            r.LastRunAt = lastRun;
            return Task.FromResult(1);
        }
    }
}
