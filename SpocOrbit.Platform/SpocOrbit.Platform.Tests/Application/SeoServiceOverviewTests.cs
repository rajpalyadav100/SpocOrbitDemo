using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-001-BE: On-Page SEO overview — summary consistency, no-crawl handling and tenant isolation.</summary>
public class SeoServiceOverviewTests
{
    private static readonly Guid OrgId = Guid.NewGuid();
    private static readonly Guid WebsiteId = Guid.NewGuid();

    private static CrawlJobRow Job(CrawlJobStatus status, Guid? websiteId = null, int pages = 200) => new()
    {
        Id = Guid.NewGuid(), WebsiteId = websiteId ?? WebsiteId, OrganizationId = OrgId, Status = (int)status,
        RequestedAt = DateTimeOffset.UtcNow, CompletedAt = status == CrawlJobStatus.Completed ? DateTimeOffset.UtcNow : null,
        PagesCrawled = pages
    };

    private static SeoService Build(FakeSeoFindings findings, params CrawlJobRow[] jobs) =>
        new(findings, new FakeWebsiteRepo(OrgId, WebsiteId), new FakeCrawlJobs(jobs), null!, null!, new(), new FakeEntitlements(true),
            new FakeIssueStatusService(new(), (_, _) => 0)); // GAP-27: GAP-18 issue-status port

    [Fact]
    public async Task GetOverview_CompletedCrawl_TotalEqualsSeveritySumAndPercentageUsesPagesCrawled()
    {
        var findings = new FakeSeoFindings
        {
            Counts = { new() { Severity = (int)SeoSeverity.Error, FindingCount = 3 }, new() { Severity = (int)SeoSeverity.Warning, FindingCount = 5 },
                       new() { Severity = (int)SeoSeverity.Info, FindingCount = 2 } },
            Rules = { new() { RuleCode = "SEO_TITLE_MISSING", Category = (int)SeoCategory.Content, Severity = (int)SeoSeverity.Error, PagesAffected = 10 } }
        };

        var overview = await Build(findings, Job(CrawlJobStatus.Completed)).GetOverviewAsync(OrgId, WebsiteId, null);

        overview.Summary.Should().NotBeNull();
        overview.Summary!.Errors.Should().Be(3);
        overview.Summary.Warnings.Should().Be(5);
        overview.Summary.Info.Should().Be(2);
        overview.Summary.TotalIssues.Should().Be(10);
        overview.Summary.PagesCrawled.Should().Be(200);
        overview.TopIssues.Should().ContainSingle().Which.PercentageOfPages.Should().Be(5.0);
        overview.Website.VerificationStatus.Should().Be(nameof(WebsiteVerificationStatus.Verified));
    }

    [Fact]
    public async Task GetOverview_NoCompletedCrawl_ReturnsNullSummaryInsteadOfZeroCounts()
    {
        var findings = new FakeSeoFindings { Counts = { new() { Severity = (int)SeoSeverity.Error, FindingCount = 3 } } };

        var none = await Build(findings).GetOverviewAsync(OrgId, WebsiteId, null);
        var running = await Build(findings, Job(CrawlJobStatus.Running)).GetOverviewAsync(OrgId, WebsiteId, null);

        none.LatestCrawl.Should().BeNull();
        none.Summary.Should().BeNull();
        running.LatestCrawl!.Status.Should().Be(nameof(CrawlJobStatus.Running));
        running.Summary.Should().BeNull();
    }

    [Fact]
    public async Task GetOverview_AnotherOrganization_IsNotFound()
    {
        var act = () => Build(new FakeSeoFindings(), Job(CrawlJobStatus.Completed)).GetOverviewAsync(Guid.NewGuid(), WebsiteId, null);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetOverview_CrawlJobOfAnotherWebsite_IsNotFound()
    {
        var otherWebsiteJob = Job(CrawlJobStatus.Completed, websiteId: Guid.NewGuid());

        var act = () => Build(new FakeSeoFindings(), otherWebsiteJob).GetOverviewAsync(OrgId, WebsiteId, otherWebsiteJob.Id);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    private sealed class FakeSeoFindings : ISeoFindingRepository
    {
        public List<SeoSeverityCountRow> Counts { get; } = new();
        public List<SeoTopRuleRow> Rules { get; } = new();

        public Task<IReadOnlyList<SeoSeverityCountRow>> GetCurrentSeverityCountsAsync(Guid o, Guid w, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SeoSeverityCountRow>>(Counts);
        public Task<IReadOnlyList<SeoTopRuleRow>> GetTopRulesAsync(Guid o, Guid w, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SeoTopRuleRow>>(Rules);
        public Task<IReadOnlyList<SeoTopPageRow>> GetTopPagesAsync(Guid o, Guid w, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SeoTopPageRow>>(Array.Empty<SeoTopPageRow>());
        public Task<IReadOnlyList<SeoFindingRow>> ListRecentCurrentAsync(Guid o, Guid w, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SeoFindingRow>>(Array.Empty<SeoFindingRow>());

        public Task UpsertAsync(Guid o, Guid w, Guid? j, string r, int c, int s, string u, string? e, string d, string f, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<SeoFindingRow>> ListAsync(Guid o, Guid w, SeoCategory? c, SeoSeverity? s, FindingStatus? st, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SeoFindingRow?> GetByIdAsync(Guid o, Guid w, Guid f, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SeoFindingRow?> UpdateStatusAsync(Guid o, Guid w, Guid f, FindingStatus s, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
