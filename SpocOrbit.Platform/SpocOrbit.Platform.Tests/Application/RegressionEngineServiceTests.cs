using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Monitoring;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Crawling;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public class RegressionEngineServiceTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();

    private static RegressionEngineService BuildService(FakeComparisons comparisons, FakeJobs jobs,
        FakeSummaryCache? cache = null, ProblemsOptions? options = null) =>
        new(comparisons, jobs, new FakeWebsites(), cache ?? new FakeSummaryCache(), options ?? new ProblemsOptions(),
            NullLogger<RegressionEngineService>.Instance);

    [Fact]
    public async Task RunComparisonAsync_NoPreviousComparison_EverythingIsBaseline_NeverNew()
    {
        // Acceptance criteria: existing technical debt does not fail as new. The very first crawl
        // (or first since this feature went live) must classify everything Baseline, not New.
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var comparisons = new FakeComparisons
        {
            Current = new List<CurrentFindingRow>
            {
                new("Seo", Guid.NewGuid(), "fp-1", "SEO_TITLE_MISSING", DateTimeOffset.UtcNow.AddDays(-400), 2),
                new("Accessibility", Guid.NewGuid(), "fp-2", "A11Y_COLOR_CONTRAST", DateTimeOffset.UtcNow.AddDays(-400), 2),
            },
            PreviousComparison = null,
        };
        var svc = BuildService(comparisons, jobs);

        await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.SavedItems.Should().HaveCount(2);
        comparisons.SavedItems.Should().OnlyContain(i => i.Classification == "Baseline");
        comparisons.SavedItems.Should().NotContain(i => i.Classification == "New");
        comparisons.SavedIsBaseline.Should().BeTrue();
    }

    [Fact]
    public async Task RunComparisonAsync_FingerprintInBothCrawls_IsUnchanged()
    {
        var jobId = Guid.NewGuid();
        var findingId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var comparisons = new FakeComparisons
        {
            Current = new List<CurrentFindingRow> { new("Seo", findingId, "fp-1", "SEO_TITLE_MISSING", DateTimeOffset.UtcNow.AddDays(-30), 2) },
            PreviousComparison = MakeSummary(),
            PreviousActiveItems = new List<ComparisonItemRow> { MakeItem("fp-1", "Unchanged") },
        };
        var svc = BuildService(comparisons, jobs);

        await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.SavedItems.Should().ContainSingle(i => i.Fingerprint == "fp-1" && i.Classification == "Unchanged");
    }

    [Fact]
    public async Task RunComparisonAsync_FingerprintOnlyInPrevious_IsResolved()
    {
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var comparisons = new FakeComparisons
        {
            Current = new List<CurrentFindingRow>(),
            PreviousComparison = MakeSummary(),
            PreviousActiveItems = new List<ComparisonItemRow> { MakeItem("fp-gone", "Unchanged") },
        };
        var svc = BuildService(comparisons, jobs);

        await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.SavedItems.Should().ContainSingle(i => i.Fingerprint == "fp-gone" && i.Classification == "Resolved");
    }

    [Fact]
    public async Task RunComparisonAsync_AbsentButPageNotRechecked_IsNotRechecked_NeverResolved()
    {
        // BE-PROB-001: "not detected" only means fixed when the page was actually checked again.
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var comparisons = new FakeComparisons
        {
            PreviousComparison = MakeSummary(),
            PreviousActiveItems = new List<ComparisonItemRow> { MakeItem("fp-unchecked", "Unchanged") },
            PagesRechecked = false
        };

        await BuildService(comparisons, jobs).RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.SavedItems.Should().ContainSingle(i => i.Fingerprint == "fp-unchecked" && i.Classification == "NotRechecked");
        comparisons.SavedItems.Should().NotContain(i => i.Classification == "Resolved");
    }

    [Fact]
    public async Task RunComparisonAsync_UncheckedForTooManyCrawls_LeavesTheCurrentSet()
    {
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var options = new ProblemsOptions { NotRecheckedMaxCrawls = 4 };
        var comparisons = new FakeComparisons
        {
            PreviousComparison = MakeSummary(),
            PreviousActiveItems = new List<ComparisonItemRow> { MakeItem("fp-stale", "NotRechecked") },
            PagesRechecked = false,
            NotRecheckedCrawlsSoFar = 4 // this crawl would be the 5th in a row
        };

        await BuildService(comparisons, jobs, options: options).RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.SavedItems.Should().BeEmpty();
    }

    [Fact]
    public async Task RunComparisonAsync_AppliesProblemState_AndEvictsTheOrganizationsSummaryCache()
    {
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var comparisons = new FakeComparisons { PreviousComparison = null };
        var cache = new FakeSummaryCache();

        await BuildService(comparisons, jobs, cache).RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.AppliedStates.Should().ContainSingle().Which.JobId.Should().Be(jobId);
        cache.Evictions.Should().Be(1);
    }

    [Fact]
    public async Task RunComparisonAsync_ProblemStateFails_ComparisonIsStillSaved_AndNothingThrows()
    {
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var comparisons = new FakeComparisons { ThrowOnApply = true };
        var cache = new FakeSummaryCache();

        var act = async () => await BuildService(comparisons, jobs, cache).RunComparisonAsync(OrgId, WebsiteId, jobId);

        await act.Should().NotThrowAsync();
        comparisons.SaveCalled.Should().BeTrue();
        cache.Evictions.Should().Be(0); // nothing changed on the findings, so nothing to refresh
    }

    [Fact]
    public async Task RunComparisonAsync_FingerprintFirstSeenDuringThisCrawl_NotInPrevious_IsNew()
    {
        var jobStart = DateTimeOffset.UtcNow;
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, startedAt: jobStart) };
        var comparisons = new FakeComparisons
        {
            Current = new List<CurrentFindingRow> { new("Seo", Guid.NewGuid(), "fp-new", "SEO_BROKEN_PAGE", jobStart.AddSeconds(5), 2) },
            PreviousComparison = MakeSummary(),
            PreviousActiveItems = new List<ComparisonItemRow>(),
        };
        var svc = BuildService(comparisons, jobs);

        await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.SavedItems.Should().ContainSingle(i => i.Fingerprint == "fp-new" && i.Classification == "New");
    }

    [Fact]
    public async Task RunComparisonAsync_FingerprintExistedBeforePreviousCrawl_AbsentThen_BackNow_IsRegressed()
    {
        // The core regression scenario: an issue existed well before the immediately preceding
        // crawl, wasn't detected in that crawl (so it's not in the "previous" active set), and is
        // detected again now — that's a genuine regression, not a fresh "New" issue.
        var jobStart = DateTimeOffset.UtcNow;
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, startedAt: jobStart) };
        var comparisons = new FakeComparisons
        {
            Current = new List<CurrentFindingRow>
            {
                new("Seo", Guid.NewGuid(), "fp-back", "SEO_CANONICAL_MISSING", jobStart.AddDays(-90), 2),
            },
            PreviousComparison = MakeSummary(),
            PreviousActiveItems = new List<ComparisonItemRow>(),
        };
        var svc = BuildService(comparisons, jobs);

        await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.SavedItems.Should().ContainSingle(i => i.Fingerprint == "fp-back" && i.Classification == "Regressed");
    }

    [Fact]
    public async Task RunComparisonAsync_MixedScenario_ClassifiesEachFingerprintIndependently()
    {
        var jobStart = DateTimeOffset.UtcNow;
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, startedAt: jobStart) };
        var comparisons = new FakeComparisons
        {
            Current = new List<CurrentFindingRow>
            {
                new("Seo", Guid.NewGuid(), "fp-unchanged", "SEO_TITLE_MISSING", jobStart.AddDays(-60), 2),
                new("Seo", Guid.NewGuid(), "fp-new", "SEO_H1_MISSING", jobStart.AddSeconds(1), 2),
                new("Accessibility", Guid.NewGuid(), "fp-regressed", "A11Y_COLOR_CONTRAST", jobStart.AddDays(-60), 2),
            },
            PreviousComparison = MakeSummary(),
            PreviousActiveItems = new List<ComparisonItemRow>
            {
                MakeItem("fp-unchanged", "Unchanged"),
                MakeItem("fp-resolved", "Unchanged"),
            },
        };
        var svc = BuildService(comparisons, jobs);

        await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);

        comparisons.SavedItems.Should().HaveCount(4);
        comparisons.SavedItems.Should().Contain(i => i.Fingerprint == "fp-unchanged" && i.Classification == "Unchanged");
        comparisons.SavedItems.Should().Contain(i => i.Fingerprint == "fp-new" && i.Classification == "New");
        comparisons.SavedItems.Should().Contain(i => i.Fingerprint == "fp-regressed" && i.Classification == "Regressed");
        comparisons.SavedItems.Should().Contain(i => i.Fingerprint == "fp-resolved" && i.Classification == "Resolved");
    }

    [Fact]
    public async Task RunComparisonAsync_JobNotFound_DoesNotThrow_SkipsQuietly()
    {
        var jobs = new FakeJobs { Job = null };
        var comparisons = new FakeComparisons();
        var svc = BuildService(comparisons, jobs);

        var act = async () => await svc.RunComparisonAsync(OrgId, WebsiteId, Guid.NewGuid());

        await act.Should().NotThrowAsync();
        comparisons.SaveCalled.Should().BeFalse();
    }

    [Fact]
    public async Task RunComparisonAsync_RepositoryThrows_NeverPropagates_CrawlJobSurvives()
    {
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var comparisons = new FakeComparisons { ThrowOnGetCurrent = true };
        var svc = BuildService(comparisons, jobs);

        var act = async () => await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task GetLatestAsync_UnknownWebsite_ThrowsNotFound()
    {
        var svc = new RegressionEngineService(new FakeComparisons(), new FakeJobs(), new FakeWebsitesNotFound(),
            new FakeSummaryCache(), new ProblemsOptions(), NullLogger<RegressionEngineService>.Instance);

        var act = async () => await svc.GetLatestAsync(OrgId, Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    // ---- helpers/fakes ----

    // ---- GAP-37: the post-crawl run may re-run the comparison for the same job after a failure ----

    [Fact]
    public async Task RunComparisonAsync_RerunForSameJob_SavesSameItemsForThatJob()
    {
        var jobId = Guid.NewGuid();
        var startedAt = DateTimeOffset.UtcNow.AddMinutes(-10);
        var jobs = new FakeJobs { Job = MakeJob(jobId, startedAt: startedAt) };
        var comparisons = new FakeComparisons
        {
            // A post-crawl module finding first written during this job.
            Current = new List<CurrentFindingRow> { new("Seo", Guid.NewGuid(), "fp-meta", "META-TITLE-MISSING", startedAt.AddMinutes(5), 2) },
            PreviousComparison = MakeSummary(),
        };
        var svc = BuildService(comparisons, jobs);

        await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);
        var first = comparisons.SavedItems;
        await svc.RunComparisonAsync(OrgId, WebsiteId, jobId);

        // SaveAsync upserts the comparison per job and replaces its items, so the same input keeps one comparison.
        comparisons.SavedJobIds.Should().Equal(jobId, jobId);
        comparisons.SavedItems.Should().BeEquivalentTo(first);
        comparisons.SavedItems.Should().ContainSingle(i => i.RuleCode == "META-TITLE-MISSING" && i.Classification == "New");
    }

    [Fact]
    public async Task RunComparisonAsync_ModuleDidNotFinish_ItsAbsentFindingsStayUnchanged_FinishedModulesResolve()
    {
        // GAP-38: Metadata failed or timed out, so its finding is absent from this crawl without being fixed.
        var jobId = Guid.NewGuid();
        var jobs = new FakeJobs { Job = MakeJob(jobId, requestedAt: DateTimeOffset.UtcNow) };
        var meta = MakeItem("fp-meta", "Unchanged");
        meta.RuleCode = "META-001";
        var tech = MakeItem("fp-tech", "Unchanged");
        tech.RuleCode = "TECH-001";
        var comparisons = new FakeComparisons
        {
            PreviousComparison = MakeSummary(),
            PreviousActiveItems = new List<ComparisonItemRow> { meta, tech }
        };

        await BuildService(comparisons, jobs).RunComparisonAsync(OrgId, WebsiteId, jobId,
            finishedModules: new HashSet<string> { PostCrawlModules.TechnicalSeo });

        comparisons.SavedItems.Should().ContainSingle(i => i.Fingerprint == "fp-meta" && i.Classification == "Unchanged");
        comparisons.SavedItems.Should().ContainSingle(i => i.Fingerprint == "fp-tech" && i.Classification == "Resolved");
    }

    private static CrawlJobRow MakeJob(Guid id, DateTimeOffset? requestedAt = null, DateTimeOffset? startedAt = null) => new()
    {
        Id = id, WebsiteId = WebsiteId, OrganizationId = OrgId, Status = 2,
        RequestedAt = requestedAt ?? startedAt ?? DateTimeOffset.UtcNow, StartedAt = startedAt
    };

    private static ComparisonSummaryRow MakeSummary() => new()
    {
        Id = Guid.NewGuid(), CrawlJobId = Guid.NewGuid(), IsBaseline = false, CreatedAt = DateTimeOffset.UtcNow.AddDays(-1)
    };

    private static ComparisonItemRow MakeItem(string fingerprint, string classification) => new()
    {
        Source = "Seo", FindingId = Guid.NewGuid(), Fingerprint = fingerprint, RuleCode = "SEO_TITLE_MISSING", Classification = classification
    };

    private sealed class FakeJobs : ICrawlJobRepository
    {
        public CrawlJobRow? Job { get; set; }
        public Task AddAsync(CrawlJob job, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetAsync(Guid organizationId, Guid jobId, CancellationToken ct = default) => Task.FromResult(Job);
        public Task<CrawlJobRow?> GetByIdempotencyKeyAsync(Guid websiteId, string idempotencyKey, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetActiveByWebsiteAsync(Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetLatestByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> GetLatestCompletedByWebsiteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CrawlJobRow>> ListByWebsiteAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> TransitionStatusAsync(Guid jobId, int expectedFrom, int to, DateTimeOffset? startedAt, DateTimeOffset? completedAt, string? error, Guid? leaseOwner, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<CrawlJobRow?> ClaimNextPendingAsync(DateTimeOffset startedAt, int leaseSeconds, int staleMinutes, CancellationToken ct = default) => throw new NotSupportedException();
        public Task SetPagesCrawledAsync(Guid jobId, int pagesCrawled, Guid? leaseOwner, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeComparisons : ICrawlComparisonRepository
    {
        public List<CurrentFindingRow> Current { get; set; } = new();
        public ComparisonSummaryRow? PreviousComparison { get; set; }
        public List<ComparisonItemRow> PreviousActiveItems { get; set; } = new();
        public bool ThrowOnGetCurrent { get; set; }
        public bool SaveCalled { get; private set; }
        public bool SavedIsBaseline { get; private set; }
        public List<ComparisonItemRow> SavedItems { get; private set; } = new();
        /// <summary>GAP-37: the crawl job of every SaveAsync call, in order.</summary>
        public List<Guid> SavedJobIds { get; } = new();

        public Task<IReadOnlyList<CurrentFindingRow>> GetCurrentFindingsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default)
        {
            if (ThrowOnGetCurrent) throw new InvalidOperationException("db unavailable");
            return Task.FromResult<IReadOnlyList<CurrentFindingRow>>(Current);
        }

        public Task<ComparisonSummaryRow?> GetPreviousComparisonAsync(Guid organizationId, Guid websiteId, Guid excludeCrawlJobId, CancellationToken ct = default) =>
            Task.FromResult(PreviousComparison);

        public Task<IReadOnlyList<ComparisonItemRow>> GetActiveItemsAsync(Guid comparisonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ComparisonItemRow>>(PreviousActiveItems);

        public Task<ComparisonSummaryRow> SaveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid? previousCrawlJobId,
            bool isBaseline, IReadOnlyList<ComparisonItemRow> items, CancellationToken ct = default)
        {
            SaveCalled = true;
            SavedJobIds.Add(crawlJobId);
            SavedIsBaseline = isBaseline;
            SavedItems = items.ToList();
            return Task.FromResult(new ComparisonSummaryRow
            {
                Id = Guid.NewGuid(), CrawlJobId = crawlJobId, PreviousCrawlJobId = previousCrawlJobId, IsBaseline = isBaseline,
                NewCount = items.Count(i => i.Classification == "New"),
                ResolvedCount = items.Count(i => i.Classification == "Resolved"),
                UnchangedCount = items.Count(i => i.Classification == "Unchanged"),
                RegressedCount = items.Count(i => i.Classification == "Regressed"),
                BaselineCount = items.Count(i => i.Classification == "Baseline"),
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        public bool PagesRechecked { get; set; } = true;
        public int NotRecheckedCrawlsSoFar { get; set; }
        public bool ThrowOnApply { get; set; }
        public List<(Guid JobId, Guid ComparisonId)> AppliedStates { get; } = new();

        public Task<IReadOnlyList<AbsentFindingStateRow>> GetAbsentFindingStatesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId,
            IReadOnlyList<ComparisonItemRow> absent, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AbsentFindingStateRow>>(absent.Select(a => new AbsentFindingStateRow
            {
                Source = a.Source, FindingId = a.FindingId, PageRechecked = PagesRechecked, NotRecheckedCrawls = NotRecheckedCrawlsSoFar
            }).ToList());

        public Task ApplyProblemStateAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, Guid comparisonId, CancellationToken ct = default)
        {
            if (ThrowOnApply) throw new InvalidOperationException("db unavailable");
            AppliedStates.Add((crawlJobId, comparisonId));
            return Task.CompletedTask;
        }

        public Task<ComparisonSummaryRow?> GetLatestAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ComparisonSummaryRow>> ListHistoryAsync(Guid organizationId, Guid websiteId, int limit, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ComparisonSummaryRow?> GetByIdAsync(Guid organizationId, Guid comparisonId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<ComparisonItemRow>> GetItemsAsync(Guid comparisonId, string? classification, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeWebsites : IWebsiteRepository
    {
        public Task AddAsync(Website website, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid o, bool a, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<WebsiteRow?> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult<WebsiteRow?>(new WebsiteRow { Id = websiteId, OrganizationId = organizationId, Name = "example.com", Url = "https://example.com" });
        public Task<bool> UrlExistsAsync(Guid o, string u, Guid? e, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateAsync(Guid o, Guid w, string n, string u, int s, int v, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateVerificationStatusAsync(Guid o, Guid w, int v, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateRenderModeAsync(Guid o, Guid w, int r, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountActiveAsync(Guid o, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeWebsitesNotFound : IWebsiteRepository
    {
        public Task AddAsync(Website website, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid o, bool a, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<WebsiteRow?> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => Task.FromResult<WebsiteRow?>(null);
        public Task<bool> UrlExistsAsync(Guid o, string u, Guid? e, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateAsync(Guid o, Guid w, string n, string u, int s, int v, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateVerificationStatusAsync(Guid o, Guid w, int v, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateRenderModeAsync(Guid o, Guid w, int r, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountActiveAsync(Guid o, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(Guid o, Guid w, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
