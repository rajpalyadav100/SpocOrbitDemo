using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Billing;
using SpocOrbit.Platform.Application.Models.Dashboard;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Models.Websites;
using SpocOrbit.Platform.Application.Ports.In;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Constants;
using SpocOrbit.Platform.Domain.Entities.Websites;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-DASH-001: dashboard aggregation - real values from the existing sources, honest "unavailable" states, tenant/website
/// scope and cache isolation. The SQL itself is not covered (there is no SQL harness).</summary>
public sealed class DashboardServiceTests
{
    private static readonly Guid Org = Guid.NewGuid();
    private static readonly Guid OtherOrg = Guid.NewGuid();
    private static readonly Guid Site = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 11, 18, 12, 0, 0, TimeSpan.Zero); // Wednesday
    private static readonly DashboardQuery All = new(null, null, null, null);
    private static readonly string[] Member = { "Member" };

    private sealed record Harness(DashboardService Svc, FakeRepo Repo, FakeWebsites Websites, FakeProblems Problems, FakePlans Plans,
        FakeEntitlements Entitlements, FakeCache Cache);

    private static Harness Build()
    {
        var repo = new FakeRepo();
        var websites = new FakeWebsites();
        var problems = new FakeProblems();
        var plans = new FakePlans();
        var entitlements = new FakeEntitlements();
        var cache = new FakeCache();
        var svc = new DashboardService(repo, websites, problems, plans, entitlements, cache, new FixedClock(),
            new DashboardOptions(), NullLogger<DashboardService>.Instance);
        return new Harness(svc, repo, websites, problems, plans, entitlements, cache);
    }

    [Fact]
    public async Task Summary_ReturnsScopedValuesFromRealSources()
    {
        var h = Build();
        h.Repo.Monitored = 3;
        h.Repo.Scans = 4;
        h.Problems.Open = 7;
        h.Plans.Current = new CurrentPlanResponse(Org, new PlanSummary(Guid.NewGuid(), "pro", "Pro", 49, "USD", true, Array.Empty<PlanFeatureDto>()),
            "Active", Now.AddDays(10));

        var result = await h.Svc.GetSummaryAsync(Org, All, default);

        result.WebsitesMonitored.Value.Should().Be(3);
        result.OpenProblems.Value.Should().Be(7);
        result.WeeklyScans.Value.Should().Be(4);
        result.CurrentPlan.Plan!.Name.Should().Be("Pro");
        result.CurrentPlan.Plan.Status.Should().Be("Active");
        result.Partial.Should().BeFalse();
        h.Repo.ScanWindow.Should().Be((new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 23, 0, 0, 0, TimeSpan.Zero)));
        h.Repo.LastOrganization.Should().Be(Org);
    }

    [Fact]
    public async Task Summary_WhenOpenProblemsFail_ReportsUnavailableAndPartialWithoutFailingOtherCards()
    {
        var h = Build();
        h.Repo.Monitored = 2;
        h.Problems.Fail = true;

        var result = await h.Svc.GetSummaryAsync(Org, All, default);

        result.OpenProblems.Available.Should().BeFalse();
        result.OpenProblems.Reason.Should().NotBeNullOrEmpty();
        result.WebsitesMonitored.Value.Should().Be(2);
        result.Partial.Should().BeTrue();
    }

    [Fact]
    public async Task Summary_WebsiteOfAnotherOrganization_IsNotFound()
    {
        var h = Build(); // the website repository knows no website for Org

        var act = () => h.Svc.GetSummaryAsync(Org, new DashboardQuery(Guid.NewGuid(), null, null, null), default);

        await act.Should().ThrowAsync<NotFoundException>();
        h.Repo.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Summary_InvalidRange_IsRejected()
    {
        var h = Build();

        var act = () => h.Svc.GetSummaryAsync(Org, new DashboardQuery(null, new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 1), null), default);

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task SeoHealth_WithoutScoredScans_ReturnsNoData()
    {
        var h = Build();

        var result = await h.Svc.GetSeoHealthAsync(Org, All, default);

        result.Available.Should().BeFalse();
        result.Score.Should().BeNull();
        result.Reason.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task SeoHealth_WithScores_AveragesLatestSnapshotScores()
    {
        var h = Build();
        h.Repo.Health.Add(new HealthSnapshotRow { WebsiteId = Guid.NewGuid(), OverallScore = 80m, CompletedAt = Now.AddDays(-1) });
        h.Repo.Health.Add(new HealthSnapshotRow { WebsiteId = Guid.NewGuid(), OverallScore = 90m, CompletedAt = Now.AddDays(-2) });

        var result = await h.Svc.GetSeoHealthAsync(Org, All, default);

        result.Available.Should().BeTrue();
        result.Score.Should().Be(85m);
        result.MaxScore.Should().Be(100);
        result.CalculatedAt.Should().Be(Now.AddDays(-1));
    }

    [Fact]
    public async Task IssuesTrend_WithoutHistory_ReturnsNoDataWithSeriesDefinitions()
    {
        var h = Build();

        var result = await h.Svc.GetIssuesTrendAsync(Org, All, default);

        result.Available.Should().BeFalse();
        result.Points.Should().BeEmpty();
        result.Series.Select(s => s.Key).Should().Contain(new[] { "new", "resolved", "regressed", "open" });
    }

    [Fact]
    public async Task IssuesTrend_BucketsByLocalDayAndKeepsOpenUnknownWhereThereIsNoSnapshot()
    {
        var h = Build();
        h.Repo.Comparisons.Add(new TrendComparisonRow { At = Now.AddDays(-1), NewCount = 3, ResolvedCount = 1, RegressedCount = 2 });
        h.Repo.Comparisons.Add(new TrendComparisonRow { At = Now.AddDays(-1).AddHours(-2), NewCount = 2, ResolvedCount = 0, RegressedCount = 0 });
        h.Repo.Snapshots.Add(new TrendSnapshotRow { WebsiteId = Site, At = Now.AddDays(-1), TotalIssues = 12 });

        var result = await h.Svc.GetIssuesTrendAsync(Org, new DashboardQuery(null, new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 18), null), default);

        result.Available.Should().BeTrue();
        result.Points.Should().HaveCount(3);
        var day = result.Points.Single(p => p.Date == new DateOnly(2026, 11, 17));
        (day.New, day.Resolved, day.Regressed, day.Open).Should().Be((5, 1, 2, (int?)12));
        result.Points.Single(p => p.Date == new DateOnly(2026, 11, 16)).Open.Should().BeNull();
    }

    [Fact]
    public async Task Capabilities_RoleWithoutAccess_DisablesEveryActionAsForbidden()
    {
        var h = Build();

        var result = await h.Svc.GetCapabilitiesAsync(Org, Array.Empty<string>(), All, default);

        result.Actions.Should().OnlyContain(a => !a.Enabled && a.ReasonCode == "forbidden");
    }

    [Fact]
    public async Task Capabilities_PlanLimitReached_DisablesAddWebsite_AndOffersNoOffPageActions()
    {
        var h = Build();
        h.Repo.Monitored = 1;
        h.Entitlements.WebsitesLimitReached = true;

        var result = await h.Svc.GetCapabilitiesAsync(Org, Member, All, default);

        result.Actions.Single(a => a.Action == "addWebsite").ReasonCode.Should().Be("limit_reached");
        result.Actions.Single(a => a.Action == "runScan").Enabled.Should().BeTrue();
        // OFF-REMOVE-001: the Off-Page quick actions were removed with the module.
        result.Actions.Select(a => a.Action).Should().BeEquivalentTo(new[] { "addWebsite", "runScan" });
    }

    [Fact]
    public async Task RecentActivity_IsNewestFirstWithFixedWordingPerSource()
    {
        var h = Build();
        h.Repo.Activity.Add(new ActivityRow { Source = "Fix", Action = "CodeCopied", WebsiteId = Site, OccurredAt = Now.AddHours(-3) });
        h.Repo.Activity.Add(new ActivityRow { Source = "Cms", Action = "Published", WebsiteId = Site, OccurredAt = Now.AddHours(-1) });

        var result = await h.Svc.GetRecentActivityAsync(Org, All, 10, default);

        result.Items.Select(i => i.OccurredAt).Should().BeInDescendingOrder();
        result.Items[0].Description.Should().Be("CMS change: Published");
        result.Items[1].Description.Should().Be("Fix Center: Code copied");
        result.Items[1].Route.Should().Be($"/websites/{Site}");
    }

    [Fact]
    public async Task Cache_IsIsolatedPerOrganizationAndReusedWithinOne()
    {
        var h = Build();
        h.Repo.Monitored = 1;
        await h.Svc.GetSummaryAsync(Org, All, default);
        var callsAfterFirst = h.Repo.Calls;

        await h.Svc.GetSummaryAsync(Org, All, default); // same org + filters: served from the cache
        h.Repo.Calls.Should().Be(callsAfterFirst);

        h.Repo.Monitored = 9;
        var other = await h.Svc.GetSummaryAsync(OtherOrg, All, default); // another tenant never sees Org's entry
        other.WebsitesMonitored.Value.Should().Be(9);
        other.Scope.OrganizationId.Should().Be(OtherOrg);
    }

    private sealed class FixedClock : IClock { public DateTimeOffset UtcNow => Now; }

    private sealed class FakeCache : IDashboardCache
    {
        private readonly Dictionary<(Guid, string), object> _entries = new();

        public async Task<(T Value, bool CacheHit)> GetOrCreateAsync<T>(Guid organizationId, string key, TimeSpan ttl, Func<Task<T>> factory)
        {
            if (_entries.TryGetValue((organizationId, key), out var hit)) return ((T)hit, true);
            var value = await factory();
            _entries[(organizationId, key)] = value!;
            return (value, false);
        }

        public void EvictOrganization(Guid organizationId)
        {
            foreach (var k in _entries.Keys.Where(k => k.Item1 == organizationId).ToList()) _entries.Remove(k);
        }
    }

    private sealed class FakeRepo : IDashboardRepository
    {
        public int Monitored, Scans, Calls;
        public Guid LastOrganization;
        public (DateTimeOffset, DateTimeOffset) ScanWindow;
        public List<HealthSnapshotRow> Health { get; } = new();
        public List<TrendComparisonRow> Comparisons { get; } = new();
        public List<TrendSnapshotRow> Snapshots { get; } = new();
        public List<ActivityRow> Activity { get; } = new();

        private T Hit<T>(Guid org, T value) { Calls++; LastOrganization = org; return value; }

        public Task<int> CountMonitoredWebsitesAsync(Guid o, Guid? w, CancellationToken ct = default) => Task.FromResult(Hit(o, Monitored));

        public Task<int> CountCompletedScansAsync(Guid o, Guid? w, DateTimeOffset s, DateTimeOffset e, CancellationToken ct = default)
        {
            ScanWindow = (s, e);
            return Task.FromResult(Hit(o, Scans));
        }

        public Task<bool> HasActiveCrawlAsync(Guid o, Guid w, CancellationToken ct = default) => Task.FromResult(Hit(o, false));
        public Task<IReadOnlyList<WebsiteOverviewRow>> ListWebsiteOverviewAsync(Guid o, Guid? w, int skip, int take, CancellationToken ct = default) =>
            Task.FromResult(Hit<IReadOnlyList<WebsiteOverviewRow>>(o, Array.Empty<WebsiteOverviewRow>()));
        public Task<IReadOnlyList<HealthSnapshotRow>> ListLatestHealthAsync(Guid o, Guid? w, CancellationToken ct = default) =>
            Task.FromResult(Hit<IReadOnlyList<HealthSnapshotRow>>(o, Health));
        public Task<IReadOnlyList<TrendComparisonRow>> ListTrendComparisonsAsync(Guid o, Guid? w, DateTimeOffset s, DateTimeOffset e, CancellationToken ct = default) =>
            Task.FromResult(Hit<IReadOnlyList<TrendComparisonRow>>(o, Comparisons));
        public Task<IReadOnlyList<TrendSnapshotRow>> ListTrendSnapshotsAsync(Guid o, Guid? w, DateTimeOffset s, DateTimeOffset e, CancellationToken ct = default) =>
            Task.FromResult(Hit<IReadOnlyList<TrendSnapshotRow>>(o, Snapshots));
        public Task<IReadOnlyList<ActivityRow>> ListRecentActivityAsync(Guid o, Guid? w, int limit, CancellationToken ct = default) =>
            Task.FromResult(Hit<IReadOnlyList<ActivityRow>>(o, Activity));
    }

    /// <summary>Knows no website: every lookup is a cross-tenant miss, as for a tampered websiteId.</summary>
    private sealed class FakeWebsites : IWebsiteRepository
    {
        public Task<WebsiteRow?> GetAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => Task.FromResult<WebsiteRow?>(null);
        public Task AddAsync(Website website, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<WebsiteRow>> ListAsync(Guid organizationId, bool includeArchived, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> UrlExistsAsync(Guid organizationId, string url, Guid? excludeWebsiteId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateAsync(Guid organizationId, Guid websiteId, string name, string url, int status, int verificationStatus, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateVerificationStatusAsync(Guid organizationId, Guid websiteId, int verificationStatus, CancellationToken ct = default) => throw new NotSupportedException();
        public Task UpdateRenderModeAsync(Guid organizationId, Guid websiteId, int renderMode, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<int> CountActiveAsync(Guid organizationId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task DeleteAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeProblems : IProblemService
    {
        public int Open;
        public bool Fail;

        public Task<ProblemOverviewDto> GetOverviewAsync(Guid organizationId, ProblemFilters filters, CancellationToken ct = default)
        {
            if (Fail) throw new InvalidOperationException("boom");
            return Task.FromResult(new ProblemOverviewDto(Open, new Dictionary<string, int>(), new Dictionary<string, int>(), new Dictionary<string, int>(),
                0, Array.Empty<WebsiteProblemCountDto>(), 0, 0, 0, null, Array.Empty<string>(), Now));
        }

        public Task<ProblemDashboardResponse> GetDashboardAsync(Guid organizationId, ProblemFilters filters, PageRequest page, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ProblemFilterOptionsDto> GetFilterOptionsAsync(Guid organizationId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<ProblemDetailDto> GetDetailAsync(Guid organizationId, ProblemSource source, Guid findingId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakePlans : IPlanService
    {
        public CurrentPlanResponse Current = new(Org, new PlanSummary(Guid.NewGuid(), "free", "Free", 0, "USD", true, Array.Empty<PlanFeatureDto>()), "Active", null);
        public Task<CurrentPlanResponse> GetCurrentPlanAsync(Guid organizationId, CancellationToken ct = default) => Task.FromResult(Current);
        public Task<IReadOnlyList<PlanSummary>> ListPlansAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<long?> GetFeatureLimitAsync(Guid organizationId, string featureCode, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeEntitlements : IEntitlementService
    {
        public bool WebsitesLimitReached;

        public Task<bool> IsFeatureEnabledAsync(Guid organizationId, string featureCode, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<UsageSnapshot> GetSnapshotAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult(new UsageSnapshot(organizationId, new[]
            {
                new UsageItem(FeatureCodes.MaxWebsites, 1, WebsitesLimitReached ? 1 : 0, WebsitesLimitReached ? 0 : 1, true, WebsitesLimitReached)
            }));

        public Task EnsureWithinLimitAsync(Guid organizationId, string featureCode, long increment = 1, CancellationToken ct = default) => throw new NotSupportedException();
        public Task RecordUsageAsync(Guid organizationId, string featureCode, long delta, Guid? actorUserId = null, string? note = null, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
