using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.Problems;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public class ProblemServiceTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();

    private static ProblemService Build(FakeRepo repo, FakeSummaryCache? cache = null, AccessibilityRuleSet? rules = null) =>
        new(repo, new FakeWebsiteRepo(OrgId, WebsiteId), cache ?? new FakeSummaryCache(),
            new FakeRuleCatalog(rules ?? AccessibilityRuleSet.Empty), new ProblemsOptions(), new AccessibilityOptions());

    private static ProblemFilters NoFilters() => new(null, null, null, null, null, null);

    [Fact]
    public async Task GetDashboardAsync_ForwardsOrganizationIdAndFilters_ToRepository()
    {
        // Permission test: the org id that reaches the repository must be exactly the one passed
        // in (i.e. the authenticated caller's), and filters must reach the repo unmodified —
        // nothing about the service silently widens or narrows the tenant scope.
        var repo = new FakeRepo();
        var svc = Build(repo);
        var filters = new ProblemFilters(WebsiteId, ProblemSource.Accessibility, "Accessibility",
            ProblemSeverity.Error, ProblemStatus.Regressed, "contrast");

        await svc.GetDashboardAsync(OrgId, filters, new PageRequest { Page = 2, PageSize = 10 });

        repo.ListCalls.Should().ContainSingle();
        var call = repo.ListCalls[0];
        call.OrganizationId.Should().Be(OrgId);
        call.Filters.Should().BeEquivalentTo(filters, o => o.Excluding(f => f.TitleRuleCodes)); // only the title lookup is added
        call.Page.Page.Should().Be(2);
        call.Page.PageSize.Should().Be(10);

        repo.SummaryCalls.Should().ContainSingle();
        repo.SummaryCalls[0].OrganizationId.Should().Be(OrgId);
        repo.SummaryCalls[0].WebsiteId.Should().Be(WebsiteId); // summary still scoped to the website filter
    }

    [Fact]
    public async Task GetDashboardAsync_MapsRepositoryRowsAndTotalCount_IntoPagedResult()
    {
        var repo = new FakeRepo
        {
            Rows = new List<ProblemRow>
            {
                new()
                {
                    Id = Guid.NewGuid(), Source = "Seo", WebsiteId = Guid.NewGuid(), WebsiteName = "example.com",
                    RuleCode = "SEO_TITLE_MISSING", Category = "Content", Severity = (int)ProblemSeverity.Error,
                    Url = "https://example.com/", Description = "Missing title", Status = 0,
                    ProblemStatus = (int)ProblemStatus.New, ChangeStatus = "New", Occurrences = 3,
                    FirstSeenAt = DateTimeOffset.UtcNow, LastSeenAt = DateTimeOffset.UtcNow
                }
            },
            TotalCount = 137
        };

        var result = await Build(repo).GetDashboardAsync(OrgId, NoFilters(), new PageRequest { Page = 1, PageSize = 25 });

        result.Page.TotalCount.Should().Be(137);
        result.TotalCountCapped.Should().BeFalse();
        result.Page.Items.Should().ContainSingle();
        result.Page.Items[0].Source.Should().Be("Seo");
        result.Page.Items[0].ProblemStatus.Should().Be("New");
        result.Page.Items[0].Severity.Should().Be("Error");
        result.Page.Items[0].ChangeStatus.Should().Be("New");
        result.Page.Items[0].Occurrences.Should().Be(3);
    }

    [Fact]
    public async Task GetDashboardAsync_MoreRowsThanTheCap_ReportsCappedTotal()
    {
        // The repository counts at most cap + 1 rows; that extra row means "there are more than we count".
        var repo = new FakeRepo { TotalCount = ProblemLimits.CountCap + 1 };

        var result = await Build(repo).GetDashboardAsync(OrgId, NoFilters(), new PageRequest { Page = 1, PageSize = 25 });

        result.Page.TotalCount.Should().Be(ProblemLimits.CountCap);
        result.TotalCountCapped.Should().BeTrue();
        repo.ListCalls.Single().CountCap.Should().Be(ProblemLimits.CountCap);
    }

    [Fact]
    public async Task GetDashboardAsync_WebsiteOfAnotherOrganization_IsRejected_WithoutQueryingFindings()
    {
        // Permission test: naming a website that is not the caller's is a validation error, identical whether the id
        // is unknown or belongs to another tenant, and nothing is queried.
        var repo = new FakeRepo();
        var filters = NoFilters() with { WebsiteIds = new[] { Guid.NewGuid() } };

        var act = async () => await Build(repo).GetDashboardAsync(OrgId, filters, new PageRequest());

        await act.Should().ThrowAsync<ValidationException>();
        repo.ListCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task GetDashboardAsync_SearchAlsoMatchesRuleTitles_ThroughTheirRuleCodes()
    {
        var repo = new FakeRepo();
        var rules = new AccessibilityRuleSet(new[]
        {
            FakeRuleCatalog.Rule("image-alt", "A11Y_IMAGE_ALT", "Images have alternative text"),
            FakeRuleCatalog.Rule("color-contrast", "A11Y_COLOR_CONTRAST", "Text has enough colour contrast")
        });

        await Build(repo, rules: rules).GetDashboardAsync(OrgId, NoFilters() with { Search = "alternative" }, new PageRequest());

        repo.ListCalls.Single().Filters.TitleRuleCodes.Should().Equal("A11Y_IMAGE_ALT");
    }

    [Fact]
    public async Task GetOverviewAsync_CurrentTotalsExcludeResolved_ButByChangeCountsIt()
    {
        var repo = new FakeRepo
        {
            Overview = new ProblemOverviewRows(
                new List<ProblemOverviewGroupRow>
                {
                    new() { Severity = (int)ProblemSeverity.Error, Source = "Seo", ChangeStatus = "New", ProblemCount = 4 },
                    new() { Severity = (int)ProblemSeverity.Warning, Source = "Accessibility", ChangeStatus = "Unchanged", ReviewType = "NeedsReview", ProblemCount = 2 },
                    new() { Severity = (int)ProblemSeverity.Error, Source = "Seo", ChangeStatus = "Resolved", ProblemCount = 7 }
                },
                new List<ProblemWebsiteCountRow>(),
                new List<ProblemWebsiteScanRow> { new() { WebsiteId = WebsiteId, LastCompletedAt = DateTimeOffset.UtcNow }, new() { WebsiteId = Guid.NewGuid() } },
                WebsitesWithProblems: 1)
        };

        var overview = await Build(repo).GetOverviewAsync(OrgId, NoFilters());

        overview.CurrentProblemCount.Should().Be(6);
        overview.BySeverity["Error"].Should().Be(4);
        overview.ByCategory["Accessibility"].Should().Be(2);
        overview.ByChange["Resolved"].Should().Be(7);
        overview.NeedsReviewCount.Should().Be(2);
        overview.WebsitesScanned.Should().Be(1);
        overview.WebsitesNeverScanned.Should().Be(1);
        overview.Disclaimers.Should().ContainSingle(); // accessibility problems are present
    }

    [Fact]
    public async Task GetOverviewAsync_SecondCallIsServedFromCache_UntilTheOrganizationIsEvicted()
    {
        var repo = new FakeRepo();
        var cache = new FakeSummaryCache();
        var svc = Build(repo, cache);

        await svc.GetOverviewAsync(OrgId, NoFilters());
        await svc.GetOverviewAsync(OrgId, NoFilters());
        repo.OverviewCalls.Should().Be(1);

        cache.EvictOrganization(OrgId);
        await svc.GetOverviewAsync(OrgId, NoFilters());
        repo.OverviewCalls.Should().Be(2);
    }

    [Fact]
    public async Task GetDetailAsync_RepositoryReturnsNull_ThrowsNotFound_NeverLeaksCrossTenantData()
    {
        // Permission test: a finding that exists but belongs to a different organization must come
        // back from the repository as null (its query filters by organization_id) — and the service
        // must turn that into a generic NotFound, not distinguish "doesn't exist" from "not yours".
        var repo = new FakeRepo { DetailResult = null };

        var act = async () => await Build(repo).GetDetailAsync(Guid.NewGuid(), ProblemSource.Seo, Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetDetailAsync_Found_MapsFields_AndAddsHistoryExplanationAndDisclaimer()
    {
        var detailId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var repo = new FakeRepo
        {
            DetailResult = new ProblemDetailRow
            {
                Id = detailId, Source = "Accessibility", WebsiteId = WebsiteId, WebsiteName = "site",
                RuleCode = "A11Y_COLOR_CONTRAST", Category = "Accessibility", Severity = (int)ProblemSeverity.Error,
                Url = "https://example.com/pricing", Description = "d", Status = 0,
                ProblemStatus = (int)ProblemStatus.Confirmed, ChangeStatus = "Unchanged", ConsecutiveCrawls = 3,
                FirstSeenAt = DateTimeOffset.UtcNow, LastSeenAt = DateTimeOffset.UtcNow,
                Evidence = "<button>", Selector = "button.btn", HelpUrl = "https://deque.example",
                Impact = "Serious", NeedsManualReview = false, AxeRuleId = "color-contrast", Fingerprint = "fp",
                EvidenceJson = "{\"schemaVersion\":1}", IsCurrent = true
            },
            History = new List<ProblemHistoryRow> { new() { CrawlJobId = jobId, CompletedAt = DateTimeOffset.UtcNow, Detected = "Detected" } }
        };

        var dto = await Build(repo).GetDetailAsync(OrgId, ProblemSource.Accessibility, detailId);

        dto.Id.Should().Be(detailId);
        dto.Selector.Should().Be("button.btn");
        dto.ProblemStatus.Should().Be("Confirmed");
        dto.ChangeStatus.Should().Be("Unchanged");
        dto.ChangeExplanation.Should().Contain("3 scans in a row");
        dto.History.Should().ContainSingle().Which.CrawlJobId.Should().Be(jobId);
        dto.EvidenceType.Should().Be("a11y.v1");
        dto.Disclaimer.Should().NotBeNullOrWhiteSpace();
    }

    private sealed record ListCall(Guid OrganizationId, ProblemFilters Filters, PageRequest Page, int CountCap);
    private sealed record SummaryCall(Guid OrganizationId, Guid? WebsiteId);

    private sealed class FakeRepo : IProblemRepository
    {
        public List<ProblemRow> Rows { get; set; } = new();
        public long TotalCount { get; set; }
        public ProblemDetailRow? DetailResult { get; set; }
        public List<ProblemHistoryRow> History { get; set; } = new();
        public ProblemOverviewRows Overview { get; set; } =
            new(new List<ProblemOverviewGroupRow>(), new List<ProblemWebsiteCountRow>(), new List<ProblemWebsiteScanRow>(), 0);

        public int OverviewCalls { get; private set; }
        public readonly List<ListCall> ListCalls = new();
        public readonly List<SummaryCall> SummaryCalls = new();

        public Task<(IReadOnlyList<ProblemRow> Items, long TotalCount)> ListAsync(
            Guid organizationId, ProblemFilters filters, PageRequest page, int countCap, CancellationToken ct = default)
        {
            ListCalls.Add(new ListCall(organizationId, filters, page, countCap));
            return Task.FromResult<(IReadOnlyList<ProblemRow>, long)>((Rows, TotalCount));
        }

        public Task<ProblemSummaryRow> GetSummaryAsync(Guid organizationId, Guid? websiteId, CancellationToken ct = default)
        {
            SummaryCalls.Add(new SummaryCall(organizationId, websiteId));
            return Task.FromResult(new ProblemSummaryRow());
        }

        public Task<ProblemOverviewRows> GetOverviewAsync(Guid organizationId, ProblemFilters filters, CancellationToken ct = default)
        {
            OverviewCalls++;
            return Task.FromResult(Overview);
        }

        public Task<ProblemDetailRow?> GetDetailAsync(Guid organizationId, ProblemSource source, Guid findingId, CancellationToken ct = default) =>
            Task.FromResult(DetailResult);

        public Task<IReadOnlyList<ProblemHistoryRow>> GetHistoryAsync(Guid organizationId, Guid websiteId, ProblemSource source,
            string fingerprint, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ProblemHistoryRow>>(History);

        public Task<IReadOnlyList<ProblemRuleCodeRow>> ListRuleCodesAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ProblemRuleCodeRow>>(Array.Empty<ProblemRuleCodeRow>());
    }
}
