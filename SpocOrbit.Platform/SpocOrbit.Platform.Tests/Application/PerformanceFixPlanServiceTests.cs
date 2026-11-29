using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Seo.Performance;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-012 Flow 2: page-specific fix plans. Plan creation links the page, baseline audit and recommendations; a recommendation of another page or tenant is rejected; checklist
/// status changes stamp dates, are recorded in history and drive the progress; guides never claim anything was applied (in-memory fakes, no DB or network).</summary>
public sealed class PerformanceFixPlanServiceTests
{
    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakePerformanceRepo _perf;
    private readonly FakeFixPlanRepo _plans = new();
    private readonly PerformancePageRow _page;
    private readonly Guid _baselineAudit = Guid.NewGuid();

    public PerformanceFixPlanServiceTests()
    {
        _perf = new FakePerformanceRepo(_org, _site);
        _page = _perf.AddPage("/home");
        // A finished baseline audit that measured the page.
        _perf.Audits.Add(new PerformanceAuditRow { Id = _baselineAudit, WebsiteId = _site, CrawlJobId = _perf.Job, Devices = "Mobile", Provider = "PageSpeed Insights", Status = PerformanceAuditStatuses.Completed, RequestedAt = new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero) });
        _perf.Metrics.Add(new PerformanceMetricInsert(_baselineAudit, _page.CrawlPageId, _page.Url, "Lab", "PageSpeed Insights", null, "Mobile", "SCORE", "Performance score", 60m, "", null, new DateTimeOffset(2026, 11, 1, 9, 5, 0, TimeSpan.Zero), null));
    }

    private PerformanceFixPlanService Service() => new(_plans, _perf, new FakeWebsiteRepo(_org, _site), new FixedClock(), NullLogger<PerformanceFixPlanService>.Instance);

    private Guid AddRecommendation(PerformancePageRow page, string title)
    {
        var rec = new PerformanceRecommendationRow
        {
            Id = Guid.NewGuid(), WebsiteId = _site, AuditId = _baselineAudit, CrawlPageId = page.CrawlPageId, PageUrl = page.Url, MetricCode = "LCP", Category = PerformanceRuleCatalog.LcpCategory,
            RuleCode = PerformanceRuleCatalog.Rules[0].Code, Title = title, Description = "Description", SuggestedAction = "Do the thing", Priority = "High", Effort = "Low"
        };
        _perf.Recommendations.Add(rec);
        return rec.Id;
    }

    [Fact]
    public async Task CreatePlan_ForPage_LinksPageBaselineAndRecommendationsAndRecordsHistory()
    {
        var rec = AddRecommendation(_page, "Optimize images");

        var plan = await Service().CreatePlanAsync(_org, _user, _site, _page.CrawlPageId, new FixPlanCreateInput("Speed up home", null, 90m, null, new[] { rec }));

        plan.PageId.Should().Be(_page.CrawlPageId);
        plan.WebsiteId.Should().Be(_site);
        plan.OrganizationId.Should().Be(_org);
        plan.BaselineAuditId.Should().Be(_baselineAudit);
        plan.TargetScore.Should().Be(90m);
        plan.Items.Should().ContainSingle().Which.RecommendationId.Should().Be(rec);
        _plans.History.Select(h => h.EventType).Should().Equal(PerformanceFixEvents.PlanCreated, PerformanceFixEvents.ItemAdded);
        _plans.History.Should().OnlyContain(h => h.ChangedBy == _user && h.CrawlPageId == _page.CrawlPageId);
    }

    [Fact]
    public async Task CreatePlan_RecommendationOfAnotherPageOrTenant_IsRejectedAndNothingIsStored()
    {
        var other = _perf.AddPage("/pricing");
        var foreign = AddRecommendation(other, "Defer JavaScript");

        var act = () => Service().CreatePlanAsync(_org, _user, _site, _page.CrawlPageId, new FixPlanCreateInput("Plan", null, null, null, new[] { foreign }));
        await act.Should().ThrowAsync<NotFoundException>();
        _plans.Plans.Should().BeEmpty();
        _plans.History.Should().BeEmpty();

        var otherTenant = () => Service().CreatePlanAsync(Guid.NewGuid(), _user, _site, _page.CrawlPageId, new FixPlanCreateInput("Plan", null, null, null, null));
        await otherTenant.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task AddItem_RecommendationAlreadyOnPlan_IsConflict()
    {
        var rec = AddRecommendation(_page, "Enable caching");
        var service = Service();
        var plan = await service.CreatePlanAsync(_org, _user, _site, _page.CrawlPageId, new FixPlanCreateInput("Plan", null, null, null, new[] { rec }));

        var act = () => service.AddItemAsync(_org, _user, _site, plan.Id, new FixPlanItemInput(rec, null, null, null, null, null, null, null, null));

        await act.Should().ThrowAsync<ConflictException>();
        _plans.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task UpdateItemStatus_StampsDatesRecordsHistoryAndProgressFollowsTheItems()
    {
        var first = AddRecommendation(_page, "Optimize images");
        var second = AddRecommendation(_page, "Enable caching");
        var service = Service();
        var plan = await service.CreatePlanAsync(_org, _user, _site, _page.CrawlPageId, new FixPlanCreateInput("Plan", null, null, null, new[] { first, second }));
        var item = plan.Items.First();

        var started = await service.UpdateItemStatusAsync(_org, _user, _site, plan.Id, item.Id, new FixPlanStatusInput("InProgress", null));
        started.StartedAt.Should().NotBeNull();
        started.CompletedAt.Should().BeNull();

        var done = await service.UpdateItemStatusAsync(_org, _user, _site, plan.Id, item.Id, new FixPlanStatusInput("Completed", "Converted to WebP"));
        done.CompletedAt.Should().NotBeNull();
        done.Notes.Should().Be("Converted to WebP");

        // Repeating the same status changes nothing and adds no history.
        await service.UpdateItemStatusAsync(_org, _user, _site, plan.Id, item.Id, new FixPlanStatusInput("Completed", null));
        var changes = _plans.History.Where(h => h.EventType == PerformanceFixEvents.ItemStatusChanged).ToList();
        changes.Select(h => (h.PreviousStatus, h.NewStatus)).Should().Equal(("Pending", "InProgress"), ("InProgress", "Completed"));

        var progress = await service.GetProgressAsync(_org, _site, plan.Id);
        progress.Counts.Total.Should().Be(2);
        progress.Counts.Completed.Should().Be(1);
        progress.Counts.Pending.Should().Be(1);
        progress.Counts.CompletionPercent.Should().Be(50);
        progress.BaselineScores.Should().ContainSingle().Which.Value.Should().Be(60m);
        progress.MetricImprovements.Should().BeEmpty("no comparable post-fix measurement exists yet");
        progress.ImpactUnavailableReason.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task UpdateItemStatus_UnknownStatusOrOtherTenantsPlan_IsRejected()
    {
        var rec = AddRecommendation(_page, "Optimize images");
        var service = Service();
        var plan = await service.CreatePlanAsync(_org, _user, _site, _page.CrawlPageId, new FixPlanCreateInput("Plan", null, null, null, new[] { rec }));
        var itemId = plan.Items.Single().Id;

        var invalid = () => service.UpdateItemStatusAsync(_org, _user, _site, plan.Id, itemId, new FixPlanStatusInput("Done", null));
        await invalid.Should().ThrowAsync<ValidationException>();

        var otherTenant = () => Service().UpdateItemStatusAsync(Guid.NewGuid(), _user, _site, plan.Id, itemId, new FixPlanStatusInput("Completed", null));
        await otherTenant.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetItemGuide_FromRecommendation_GivesStepsAndNeverClaimsAChangeWasApplied()
    {
        var rec = AddRecommendation(_page, "Optimize images");
        var service = Service();
        var plan = await service.CreatePlanAsync(_org, _user, _site, _page.CrawlPageId, new FixPlanCreateInput("Plan", null, null, null, new[] { rec }));

        var guide = await service.GetItemGuideAsync(_org, _site, plan.Id, plan.Items.Single().Id);

        guide.AffectedMetric.Should().Be("LCP");
        guide.Steps.Should().NotBeEmpty();
        guide.ValidationInstructions.Should().NotBeEmpty();
        guide.AiExplanationAvailable.Should().BeFalse();
        guide.Notice.Should().Contain("does not change your website");
    }
}
