using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.AuditNotifications;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-002: crawl configuration service and job detail / history service (in-memory fakes, no DB).</summary>
public sealed class CrawlConfigurationAndHistoryTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();

    // ---- configuration ----

    private static (CrawlConfigurationService svc, FakeCrawlConfigRepo repo) BuildConfig(long? planMaxPages = null)
    {
        var repo = new FakeCrawlConfigRepo();
        return (new CrawlConfigurationService(repo, new FakeSite(), new FakePlanEntitlements(planMaxPages), new CrawlerOptions()), repo);
    }

    [Fact]
    public async Task Get_WithoutSavedConfiguration_ReturnsSafeDefaultsAndServerMaximums()
    {
        var (svc, _) = BuildConfig();

        var dto = await svc.GetAsync(Org, Site);

        dto.ConfigurationId.Should().BeNull();
        dto.Limits.MaxPages.Should().BeLessThanOrEqualTo(dto.ServerMaximums.MaxPages);
        dto.Sources.Should().Be(new CrawlSourcesDto(true, true, true));
        dto.Policy.Should().Be(new CrawlPolicyDto(true, true, true, true));
    }

    [Fact]
    public async Task Save_ValidInput_PersistsAndIsReadBack()
    {
        var (svc, repo) = BuildConfig();

        var dto = await svc.SaveAsync(Org, Site, null, Guid.NewGuid(), new SaveCrawlConfigurationInput(
            "Weekly crawl", new CrawlLimitsInput(200, 3, null, null, null, null), new CrawlSourcesInput(true, false, true),
            new[] { "https://s.com/products" }, new[] { "partner.com" }, new CrawlPolicyInput(true, false)));

        dto.ConfigurationId.Should().NotBeNull();
        dto.Limits.MaxPages.Should().Be(200);
        dto.Sources.Sitemap.Should().BeFalse();
        dto.SeedUrls.Should().Equal("https://s.com/products");
        dto.AllowedDomains.Should().Equal("partner.com");
        dto.Policy.FollowRedirects.Should().BeFalse();
        repo.Rows.Should().ContainSingle(r => r.OrganizationId == Org);
    }

    [Fact]
    public async Task Save_AboveServerMaximumOrPlanLimit_IsRejected()
    {
        var (svc, repo) = BuildConfig(planMaxPages: 25);

        await svc.Invoking(s => s.SaveAsync(Org, Site, null, null,
                new SaveCrawlConfigurationInput(null, new CrawlLimitsInput(100, null, null, null, null, null), null, null, null, null)))
            .Should().ThrowAsync<ValidationException>();
        repo.Rows.Should().BeEmpty();
    }

    // DG-ON-XXX: per-website selection of the analyses that run automatically after each crawl.
    [Fact]
    public async Task PostCrawlAnalyses_DefaultExcludePerformance_SavedSelectionIsKeptInRunOrder_UnknownIsRejected()
    {
        var (svc, repo) = BuildConfig();

        (await svc.GetAsync(Org, Site)).PostCrawlAnalyses.Should().Equal(SpocOrbit.Platform.Domain.Constants.PostCrawlModules.Defaults)
            .And.NotContain("PagePerformance");

        var saved = await svc.SaveAsync(Org, Site, null, null, new SaveCrawlConfigurationInput(
            null, null, null, null, null, null, new[] { "recommendations", "PagePerformance", "Metadata" }));
        saved.PostCrawlAnalyses.Should().Equal("Metadata", "PagePerformance", "Recommendations");

        // Omitting the field keeps the saved selection.
        (await svc.SaveAsync(Org, Site, null, null, new SaveCrawlConfigurationInput("Renamed", null, null, null, null, null)))
            .PostCrawlAnalyses.Should().Equal("Metadata", "PagePerformance", "Recommendations");

        await svc.Invoking(s => s.SaveAsync(Org, Site, null, null, new SaveCrawlConfigurationInput(
                null, null, null, null, null, null, new[] { "Metadata", "DeleteEverything" })))
            .Should().ThrowAsync<ValidationException>();
        repo.Rows.Should().ContainSingle();
    }

    [Fact]
    public async Task Save_ConfigurationIdFromAnotherWebsite_NotFound()
    {
        var (svc, repo) = BuildConfig();
        var foreign = repo.Seed(Org, Guid.NewGuid());

        await svc.Invoking(s => s.SaveAsync(Org, Site, foreign.Id, null, new SaveCrawlConfigurationInput(null, null, null, null, null, null)))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Get_WebsiteOfAnotherTenant_NotFound()
    {
        var (svc, _) = BuildConfig();

        await svc.Invoking(s => s.GetAsync(Guid.NewGuid(), Site)).Should().ThrowAsync<NotFoundException>();
    }

    // ---- job detail and history ----

    private static (CrawlHistoryService svc, FakeCrawlRunRepo runs) BuildHistory() => BuildHistory(new FakePostRuns());

    private static (CrawlHistoryService svc, FakeCrawlRunRepo runs) BuildHistory(FakePostRuns postRuns)
    {
        var runs = new FakeCrawlRunRepo();
        return (new CrawlHistoryService(runs, new FakeSite(), new FixedClock(new DateTimeOffset(2026, 11, 12, 9, 40, 0, TimeSpan.Zero)),
            postRuns, new FakeModuleRuns()), runs);
    }

    private static CrawlJobRow Job(Guid org, Guid site, int status = (int)CrawlJobStatus.Running) => new()
    {
        Id = Guid.NewGuid(), OrganizationId = org, WebsiteId = site, Status = status,
        RequestedAt = new DateTimeOffset(2026, 11, 12, 9, 24, 0, TimeSpan.Zero),
        StartedAt = new DateTimeOffset(2026, 11, 12, 9, 24, 5, TimeSpan.Zero),
        PagesDiscovered = 100, PagesQueued = 20, PagesCrawled = 60, PagesSkipped = 15, PagesFailed = 5, IssuesFound = 7
    };

    [Fact]
    public async Task GetJob_ReturnsPersistedCounts_BackendProgress_AndElapsed()
    {
        var (svc, runs) = BuildHistory();
        var job = Job(Org, Site);
        runs.Jobs.Add(job);

        var dto = await svc.GetJobAsync(Org, Site, job.Id);

        dto.Counts.Should().Be(new CrawlCountsDto(100, 20, 60, 15, 5));
        dto.ProgressPercent.Should().Be(80); // (60 + 15 + 5) / 100
        dto.ElapsedSeconds.Should().Be(955);  // 09:24:05 -> 09:40:00
        dto.IssuesFound.Should().Be(7);
    }

    // DG-CRAWL-XXX: the detail API returns the authoritative metric breakdown, the run's page limit and its stop reason.
    [Fact]
    public async Task GetJob_LimitReachedJob_ReturnsMetricBreakdown_LimitAndStopReason()
    {
        var (svc, runs) = BuildHistory();
        var job = Job(Org, Site, (int)CrawlJobStatus.Completed);
        job.PagesDiscovered = 30; job.PagesQueued = 0; job.PagesCrawled = 7; job.PagesSkipped = 0; job.PagesFailed = 1;
        job.UrlsFound = 49; job.UrlsDuplicate = 19; job.PagesSkippedLimit = 22; job.PageLimit = 8; job.LimitReached = true;
        job.StopReason = CrawlStopReason.PageLimitReached.ToString();
        runs.Jobs.Add(job);

        var dto = await svc.GetJobAsync(Org, Site, job.Id);

        dto.Counts.Should().Be(new CrawlCountsDto(30, 0, 7, 0, 1, Found: 49, Duplicates: 19, SkippedByLimit: 22));
        dto.PageLimit.Should().Be(8);
        dto.LimitReached.Should().BeTrue();
        dto.StopReason.Should().Be("PageLimitReached");
        dto.Status.Should().Be("Completed");
        dto.Error.Should().BeNull();
    }

    [Fact]
    public async Task GetJob_JobOfAnotherTenant_NotFound()
    {
        var (svc, runs) = BuildHistory();
        var foreign = Job(Guid.NewGuid(), Site);
        runs.Jobs.Add(foreign);

        await svc.Invoking(s => s.GetJobAsync(Org, Site, foreign.Id)).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task ListHistory_IsPagedAndScopedToTheTenantAndWebsite()
    {
        var (svc, runs) = BuildHistory();
        for (var i = 0; i < 3; i++) runs.Jobs.Add(Job(Org, Site, (int)CrawlJobStatus.Completed));
        runs.Jobs.Add(Job(Guid.NewGuid(), Site)); // another tenant's job must never appear

        var page = await svc.ListHistoryAsync(Org, Site, page: 1, pageSize: 2);

        page.TotalCount.Should().Be(3);
        page.Items.Should().HaveCount(2);
        page.PageSize.Should().Be(2);
    }

    // ---- Design gap 2: readable audit number ----

    [Fact]
    public async Task ListHistory_ReturnsTheReadableAuditNumberFromTheSameDaySequence()
    {
        var (svc, runs) = BuildHistory();
        var job = Job(Org, Site, (int)CrawlJobStatus.Completed);
        job.RequestedAt = new DateTimeOffset(2026, 11, 12, 9, 24, 0, TimeSpan.Zero);
        job.AuditSequence = 3;
        runs.Jobs.Add(job);

        var page = await svc.ListHistoryAsync(Org, Site, page: 1, pageSize: 5);

        page.Items.Single().AuditCode.Should().Be("AUD-20261112-003");
    }

    [Fact]
    public void AuditCode_UsesTheUtcDate_AndIsNullWithoutASequence()
    {
        // 00:30 on 13 Nov in UTC+05:30 is still 12 Nov in UTC.
        AuditCodes.Format(new DateTimeOffset(2026, 11, 13, 0, 30, 0, TimeSpan.FromHours(5.5)), 1).Should().Be("AUD-20261112-001");
        AuditCodes.Format(DateTimeOffset.UtcNow, null).Should().BeNull();
        AuditCodes.Format(DateTimeOffset.UtcNow, 0).Should().BeNull();
    }

    // ---- GAP-08: post-crawl analyses of a job ----

    [Fact]
    public async Task GetPostRuns_ReturnsRunStatusAndEveryModule()
    {
        var postRuns = new FakePostRuns();
        var (svc, runs) = BuildHistory(postRuns);
        var job = Job(Org, Site, (int)CrawlJobStatus.Completed);
        runs.Jobs.Add(job);
        var finished = new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero);
        postRuns.Row = new PostCrawlRunRow
        {
            OrganizationId = Org, WebsiteId = Site, CrawlJobId = job.Id, ModulesJson = """["Sitemaps"]""",
            ResultsJson = """[{"module":"Sitemaps","outcome":"Skipped","message":"No sitemap found."}]""",
            Status = PostCrawlStatuses.Completed, CompletedAt = finished
        };

        var dto = await svc.GetPostRunsAsync(Org, Site, job.Id);

        dto.RunStatus.Should().Be(PostCrawlStatuses.Completed);
        dto.CompletedAt.Should().Be(finished);
        dto.Modules.Should().HaveCount(PostCrawlModules.All.Count);
        dto.Modules.Single(m => m.Module == PostCrawlModules.Sitemaps)
            .Should().Be(new CrawlPostRunModuleDto(PostCrawlModules.Sitemaps, PostCrawlModuleStatuses.Skipped, "No sitemap found.", finished));
    }

    [Fact]
    public async Task GetPostRuns_JobWithoutPostCrawlRun_ReturnsEmptyModules()
    {
        var (svc, runs) = BuildHistory();
        var job = Job(Org, Site, (int)CrawlJobStatus.Completed);
        runs.Jobs.Add(job);

        var dto = await svc.GetPostRunsAsync(Org, Site, job.Id);

        dto.RunStatus.Should().BeNull();
        dto.Modules.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPostRuns_JobOfAnotherTenant_NotFound()
    {
        var (svc, runs) = BuildHistory();
        var foreign = Job(Guid.NewGuid(), Site, (int)CrawlJobStatus.Completed);
        runs.Jobs.Add(foreign);

        await svc.Invoking(s => s.GetPostRunsAsync(Org, Site, foreign.Id)).Should().ThrowAsync<NotFoundException>();
    }

    // ---- fakes ----

    /// <summary>GAP-08: one post-crawl run, returned only for its own organization and job.</summary>
    private sealed class FakePostRuns : IPostCrawlRunRepository
    {
        public PostCrawlRunRow? Row;
        public Task<PostCrawlRunRow?> GetByJobAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Row is not null && Row.OrganizationId == organizationId && Row.CrawlJobId == crawlJobId ? Row : null);
        public Task<bool> TryCreateAsync(PostCrawlRunRow run, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<PostCrawlRunRow?> ClaimNextDueAsync(DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken ct = default) => throw new NotSupportedException();
        public Task SaveAsync(Guid id, string stage, string status, string? resultsJson, int attemptCount, DateTimeOffset nextAttemptAt, DateTimeOffset? completedAt, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountActiveModuleRunsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    /// <summary>GAP-08: no module has its own run yet; only the module-results read is used.</summary>
    private sealed class FakeModuleRuns : IAuditNotificationRepository
    {
        public Task<IReadOnlyList<CrawlModuleResultRow>> GetJobModuleResultsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CrawlModuleResultRow>>(Array.Empty<CrawlModuleResultRow>());
        public Task<IReadOnlyList<CrawlReportTopIssueRow>> GetJobTopIssuesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditNotificationPreferenceRow> GetPreferencesAsync(Guid organizationId, Guid userId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<AuditNotificationPreferenceRow> UpsertPreferencesAsync(Guid organizationId, Guid userId, AuditNotificationPreferenceRow preferences, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<LifecycleCountsRow> GetJobLifecycleCountsAsync(Guid organizationId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlReportSummaryRow?> GetJobReportSummaryAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<RetryableDeliveryRow>> ListRetryableAsync(int maxAttempts, DateTimeOffset failedBefore, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> TryBeginRetryAsync(Guid deliveryId, int expectedAttempt, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RowPage<AuditNotificationHistoryRow>> ListHistoryAsync(Guid organizationId, Guid? websiteId, string? status, int page, int pageSize, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FixedClock : IClock
    {
        public FixedClock(DateTimeOffset now) => UtcNow = now;
        public DateTimeOffset UtcNow { get; }
    }

    /// <summary>Resolves only the <see cref="Site"/> website, and only for <see cref="Org"/>.</summary>
    private sealed class FakeSite : IWebsiteRepository
    {
        public Task<WebsiteRow?> GetAsync(Guid org, Guid id, CancellationToken ct = default) =>
            Task.FromResult<WebsiteRow?>(org == Org && id == Site
                ? new WebsiteRow { Id = Site, OrganizationId = Org, Name = "S", Url = "https://s.com", VerificationStatus = (int)WebsiteVerificationStatus.Verified }
                : null);
        public Task AddAsync(Website website, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid o, bool a, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<WebsiteRow>>(Array.Empty<WebsiteRow>());
        public Task<bool> UrlExistsAsync(Guid o, string u, Guid? e, CancellationToken ct = default) => Task.FromResult(false);
        public Task UpdateAsync(Guid o, Guid i, string n, string u, int s, int v, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateVerificationStatusAsync(Guid o, Guid i, int v, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateRenderModeAsync(Guid o, Guid i, int r, CancellationToken ct = default) => Task.CompletedTask;
        public Task<int> CountActiveAsync(Guid o, CancellationToken ct = default) => Task.FromResult(0);
        public Task DeleteAsync(Guid o, Guid i, CancellationToken ct = default) => Task.CompletedTask;
    }
}
