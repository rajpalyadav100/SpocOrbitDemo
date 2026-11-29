using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Performance;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-012 Flow 2: re-audit through the Flow 1 audit service (same page and devices, quota respected, baseline untouched, initiator recorded) and the before/after comparison
/// (compared once, source context stored, missing data unavailable). In-memory fakes, no DB or network.</summary>
public sealed class PerformanceComparisonServiceTests
{
    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakePerformanceRepo _perf;
    private readonly FakeFixPlanRepo _plans = new();
    private readonly FakePerformanceProvider _provider = new();
    private readonly RecFakeEntitlements _entitlements = new();
    private readonly RecFakeAiClient _ai = new();
    private readonly TickingClock _clock = new();
    private readonly PerformancePageRow _page;

    public PerformanceComparisonServiceTests()
    {
        _perf = new FakePerformanceRepo(_org, _site);
        _page = _perf.AddPage("/home");
    }

    private PerformanceService Perf() =>
        new(_perf, _provider, new FakeWebsiteRepo(_org, _site), new PerfFakeVerification(), _entitlements, _ai, new PerformanceOptions { DelayBetweenCallsMs = 0, RateLimitBackoffSeconds = 0, ProviderRetries = 1 }, _clock,
            NullLogger<PerformanceService>.Instance);

    private PerformanceComparisonService Service(PerformanceService perf) =>
        new(_plans, _perf, perf, _provider, new FakeWebsiteRepo(_org, _site), _clock, NullLogger<PerformanceComparisonService>.Instance);

    private static ProviderMetric Lcp(decimal value) => new("LCP", value, PerformanceClassifier.MetricUnit("LCP"), null);

    private async Task<Guid> RunAuditAsync(PerformanceService perf, decimal score, params ProviderMetric[] lab)
    {
        _provider.Respond = (_, _) => FakePerformanceProvider.Result(score, lab: lab);
        var audit = await perf.StartAsync(_org, _user, _site, new PerformanceStartInput(null, null, null));
        (await perf.ProcessPendingAsync(TimeSpan.FromMinutes(10))).Should().Be(1);
        return audit.Id;
    }

    [Fact]
    public async Task RequestReaudit_SamePageAndDevices_QueuesOnceAndLeavesTheBaselineUntouched()
    {
        var perf = Perf();
        var baseline = await RunAuditAsync(perf, 60m, Lcp(3000m));
        var baselineMetrics = _perf.Metrics.Where(m => m.AuditId == baseline).ToList();
        var service = Service(perf);

        var reaudit = await service.RequestReauditAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceReauditInput(null));
        var again = await service.RequestReauditAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceReauditInput(null));

        reaudit.Id.Should().NotBe(baseline);
        again.Id.Should().Be(reaudit.Id, "the audit that is already queued for this page is returned");
        var targets = _perf.Targets.Where(t => t.AuditId == reaudit.Id).ToList();
        targets.Should().OnlyContain(t => t.CrawlPageId == _page.CrawlPageId);
        targets.Select(t => t.Device).Should().BeEquivalentTo("Mobile", "Desktop");

        _provider.Respond = (_, _) => FakePerformanceProvider.Result(80m, lab: new[] { Lcp(2000m) });
        await perf.ProcessPendingAsync(TimeSpan.FromMinutes(10));

        _perf.Metrics.Where(m => m.AuditId == baseline).Should().BeEquivalentTo(baselineMetrics, "re-auditing never overwrites the baseline measurements");
        var recorded = _plans.History.Should().ContainSingle(h => h.EventType == PerformanceFixEvents.ReauditRequested).Subject;
        recorded.AuditId.Should().Be(reaudit.Id);
        recorded.BaselineAuditId.Should().Be(baseline);
        recorded.ChangedBy.Should().Be(_user);
    }

    [Fact]
    public async Task RequestReaudit_PlanLimitReached_IsRejectedAndNothingIsQueued()
    {
        var perf = Perf();
        await RunAuditAsync(perf, 60m, Lcp(3000m));
        _entitlements.BlockLimit = true;

        var act = () => Service(perf).RequestReauditAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceReauditInput(null));

        await act.Should().ThrowAsync<EntitlementException>();
        _perf.Audits.Should().HaveCount(1);
        _plans.History.Should().BeEmpty();
    }

    [Fact]
    public async Task RequestReaudit_AnotherAuditOfTheWebsiteIsRunning_IsConflict()
    {
        var perf = Perf();
        await RunAuditAsync(perf, 60m, Lcp(3000m));
        var other = _perf.AddPage("/pricing");
        await perf.StartAsync(_org, _user, _site, new PerformanceStartInput(null, new[] { other.CrawlPageId }, null)); // queued, not processed

        var act = () => Service(perf).RequestReauditAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceReauditInput(null));

        await act.Should().ThrowAsync<ConflictException>();
        _plans.History.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateComparison_BaselineAndReaudit_StoresResultsOnceWithSourceContext()
    {
        var perf = Perf();
        var baseline = await RunAuditAsync(perf, 60m, Lcp(3000m));
        var service = Service(perf);
        var reaudit = await service.RequestReauditAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceReauditInput(null));
        _provider.Respond = (_, _) => FakePerformanceProvider.Result(55m, lab: new[] { Lcp(2000m) });
        await perf.ProcessPendingAsync(TimeSpan.FromMinutes(10));

        var comparison = await service.CreateComparisonAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceComparisonInput(reaudit.Id, baseline, null));

        comparison.Improved.Should().Be(2);   // LCP on Mobile and Desktop
        comparison.Regressed.Should().Be(2);  // the score dropped on both devices
        comparison.Items.Single(i => i.MetricCode == "LCP" && i.Device == "Mobile").Outcome.Should().Be(PerformanceComparisonOutcomes.Improved);
        comparison.Items.Single(i => i.MetricCode == "SCORE" && i.Device == "Mobile").Outcome.Should().Be(PerformanceComparisonOutcomes.Regressed);
        comparison.Items.Should().OnlyContain(i => i.BaselineMeasurementType == "Lab" && i.UpdatedMeasurementType == "Lab" && i.BaselineProvider == "PageSpeed Insights" && i.UpdatedProvider == "PageSpeed Insights");

        // Repeating the request returns the stored comparison: nothing is recomputed, duplicated or re-recorded.
        var repeated = await service.CreateComparisonAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceComparisonInput(reaudit.Id, baseline, null));
        repeated.Items.Should().HaveCount(comparison.Items.Count);
        _plans.Comparisons.Should().HaveCount(comparison.Items.Count);
        _plans.History.Count(h => h.EventType == PerformanceFixEvents.ComparisonCreated).Should().Be(1);
    }

    [Fact]
    public async Task CreateComparison_MetricMissingFromTheReaudit_IsUnavailableNotZero()
    {
        var perf = Perf();
        var baseline = await RunAuditAsync(perf, 60m, Lcp(3000m));
        var service = Service(perf);
        var reaudit = await service.RequestReauditAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceReauditInput(null));
        _provider.Respond = (_, _) => FakePerformanceProvider.Result(80m, lab: new[] { new ProviderMetric("CLS", 0.05m, PerformanceClassifier.MetricUnit("CLS"), null) });
        await perf.ProcessPendingAsync(TimeSpan.FromMinutes(10));

        var comparison = await service.CreateComparisonAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceComparisonInput(reaudit.Id, baseline, null));

        var lcp = comparison.Items.Single(i => i.MetricCode == "LCP" && i.Device == "Mobile");
        lcp.Outcome.Should().Be(PerformanceComparisonOutcomes.Unavailable);
        lcp.UpdatedValue.Should().BeNull();
        lcp.Difference.Should().BeNull();
        lcp.UnavailableReason.Should().NotBeNullOrEmpty();
        comparison.Items.Single(i => i.MetricCode == "SCORE" && i.Device == "Mobile").Outcome.Should().Be(PerformanceComparisonOutcomes.Improved);
    }

    [Fact]
    public async Task CreateComparison_ReauditNotFinishedOrOtherTenant_IsRejected()
    {
        var perf = Perf();
        var baseline = await RunAuditAsync(perf, 60m, Lcp(3000m));
        var service = Service(perf);
        var reaudit = await service.RequestReauditAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceReauditInput(null)); // still queued

        var running = () => service.CreateComparisonAsync(_org, _user, _site, _page.CrawlPageId, new PerformanceComparisonInput(reaudit.Id, baseline, null));
        await running.Should().ThrowAsync<ConflictException>();

        var otherTenant = () => service.ListComparisonsAsync(Guid.NewGuid(), _site, _page.CrawlPageId);
        await otherTenant.Should().ThrowAsync<NotFoundException>();
        _plans.Comparisons.Should().BeEmpty();
    }
}
