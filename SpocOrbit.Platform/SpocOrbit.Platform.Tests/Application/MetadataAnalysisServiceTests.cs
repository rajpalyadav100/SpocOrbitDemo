using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Metadata;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Metadata;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-005: tenant/audit scoping, run guards and idempotent submission, exact audit-scoped counts, extraction failures never reported as
/// missing, repeated analysis without duplicate findings, issue detail and the filtered, escaped CSV export (in-memory fakes).</summary>
public sealed class MetadataAnalysisServiceTests
{
    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _job = Guid.NewGuid();
    private readonly FakeMetadataRepo _repo;
    private readonly FakeCrawlRunRepo _runs = new();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakeAuditIssueRunStatusRepo _runStatuses = new();
    private readonly FakeIssueStatusService _issueStatus;

    public MetadataAnalysisServiceTests()
    {
        _repo = new FakeMetadataRepo(_org, _site, _job);
        _issueStatus = new FakeIssueStatusService(_repo.ReviewStatuses, _repo.MirrorRuleStatus);
    }

    private MetadataAnalysisService Service(CrawlJobStatus status = CrawlJobStatus.Completed)
    {
        _runs.Jobs.Add(new CrawlJobRow { Id = _job, WebsiteId = _site, OrganizationId = _org, Status = (int)status });
        var rules = new IMetadataRule[] { new MissingTitleRule(), new DuplicateTitleRule(), new MissingH1Rule() };
        return new MetadataAnalysisService(_repo, _runs, new FakeWebsiteRepo(_org, _site),
            new MetadataRuleEngine(rules, NullLogger<MetadataRuleEngine>.Instance), new MetadataAnalysisOptions(), new FixedClock(),
            NullLogger<MetadataAnalysisService>.Instance, _runStatuses, _issueStatus);
    }

    private const string H1 = "[{\"level\":1,\"text\":\"h\",\"order\":1}]";

    private static MetadataPageRow Row(string path, string? title, int extraction = 1, string headings = H1) => new()
    {
        CrawlPageId = Guid.NewGuid(), Url = "https://example.com" + path, CrawlStatus = 1, StatusCode = 200, ExtractionStatus = extraction,
        PageTitle = title, MetaDescription = "d", CanonicalUrl = "https://example.com" + path, Language = "en", Viewport = "v", WordCount = 100,
        HeadingsJson = headings, OpenGraphJson = "{}", SocialMetadataJson = "{}", ContentType = "text/html"
    };

    /// <summary>/a no title, /b and /c duplicate titles (after normalization), /d extraction failed, /e no H1, /f formula-looking title.</summary>
    private void SeedPages()
    {
        _repo.Pages.Add(Row("/a", null));
        _repo.Pages.Add(Row("/b", "Dup"));
        _repo.Pages.Add(Row("/c", " dup "));
        _repo.Pages.Add(Row("/d", null, extraction: 2));
        _repo.Pages.Add(Row("/e", "Unique", headings: "[]"));
        _repo.Pages.Add(Row("/f", "=cmd"));
    }

    private async Task<MetadataAnalysisService> AnalyzedAsync()
    {
        var svc = Service();
        SeedPages();
        await svc.RunAsync(_org, _site, _job);
        (await svc.ProcessPendingAsync(TimeSpan.FromMinutes(5))).Should().Be(1);
        return svc;
    }

    [Fact]
    public async Task Calls_AreTenantAndAuditScoped_OtherTenantWebsiteOrAuditGets404()
    {
        var svc = Service();

        await svc.Invoking(s => s.RunAsync(Guid.NewGuid(), _site, _job)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetSummaryAsync(_org, Guid.NewGuid(), _job)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetSummaryAsync(_org, _site, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.ListPagesAsync(Guid.NewGuid(), _site, _job, new MetadataPageFilter(null, null, null, null, null), 1, 10))
            .Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetIssueAsync(_org, _site, Guid.NewGuid(), Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Run_RejectsAnIncompleteAuditAndOneWithoutFacts_AndIsIdempotentWhileQueued()
    {
        var running = Service(CrawlJobStatus.Running);
        await running.Invoking(s => s.RunAsync(_org, _site, _job)).Should().ThrowAsync<ConflictException>();

        _runs.Jobs.Clear();
        var svc = Service();
        await svc.Invoking(s => s.RunAsync(_org, _site, _job)).Should().ThrowAsync<ConflictException>("no page facts yet");

        SeedPages();
        var first = await svc.RunAsync(_org, _site, _job);
        var second = await svc.RunAsync(_org, _site, _job);

        first.AlreadyInProgress.Should().BeFalse();
        second.AlreadyInProgress.Should().BeTrue();
        second.EvaluationId.Should().Be(first.EvaluationId);
        _repo.Evaluations.Should().ContainSingle();
    }

    [Fact]
    public async Task Analysis_ReportsMissingAndDuplicates_ExcludesExtractionFailures_AndSummaryMatchesTheSnapshot()
    {
        var svc = await AnalyzedAsync();

        var summary = await svc.GetSummaryAsync(_org, _site, _job);
        summary.Status.Should().Be("Completed");
        summary.TotalPagesAnalyzed.Should().Be(5, "the extraction-failed page is not analyzed");
        summary.PagesNotAnalyzed.Should().Be(1);
        summary.PagesWithTitle.Should().Be(4);
        summary.PagesWithH1.Should().Be(4);
        summary.TotalMetadataIssues.Should().Be(3, "1 missing title + 2 duplicate titles");
        summary.TotalHeadingIssues.Should().Be(1);
        summary.HeadingStructure.MissingH1.Should().Be(1);
        summary.KeyInsights.PagesWithTitlePercent.Should().Be(80);

        var issues = await svc.ListIssuesAsync(_org, _site, _job, new MetadataIssueFilter(null, null, null, null, null, null), 1, 20);
        var missing = issues.Items.Single(i => i.RuleCode == "META-001");
        missing.AffectedPages.Should().Be(1, "a failed extraction is not a missing title");
        missing.Status.Should().Be("Open");
        issues.Items.Single(i => i.RuleCode == "META-002").AffectedPages.Should().Be(2);
        (await svc.ListIssuesAsync(_org, _site, _job, new MetadataIssueFilter(null, null, null, null, "Heading", null), 1, 20))
            .Items.Should().OnlyContain(i => i.IssueType == "Heading");

        var pages = await svc.ListPagesAsync(_org, _site, _job, new MetadataPageFilter(null, "Failed", null, null, null), 1, 10);
        pages.Items.Should().ContainSingle().Which.Status.Should().Be("Failed");
    }

    [Fact]
    public async Task Rerun_CreatesANewSnapshotButNeverDuplicatesFindings()
    {
        var svc = await AnalyzedAsync();
        var findingsAfterFirst = _repo.Findings.Count;

        await svc.RunAsync(_org, _site, _job);
        (await svc.ProcessPendingAsync(TimeSpan.FromMinutes(5))).Should().Be(1);

        _repo.Evaluations.Count(e => e.Status == "Completed").Should().Be(2);
        _repo.Findings.Count.Should().Be(findingsAfterFirst).And.Be(4);
        _repo.Upserts.Should().Be(8, "each run upserts, the unique fingerprint prevents duplicates");
    }

    [Fact]
    public async Task IssueDetail_ReturnsEvidenceAndAffectedPages_AndAnUnknownIssueIs404()
    {
        var svc = await AnalyzedAsync();
        var issue = (await svc.ListIssuesAsync(_org, _site, _job, new MetadataIssueFilter(null, null, null, null, null, "META-002"), 1, 10)).Items.Single();

        var detail = await svc.GetIssueAsync(_org, _site, _job, issue.Id);
        detail.Issue.RuleCode.Should().Be("META-002");
        detail.RuleVersion.Should().Be(MetadataRuleCatalog.Version);
        detail.Example!.PageFactsReference.Should().Contain($"/audits/{_job}/page-facts/");
        detail.History.Should().ContainSingle();

        var affected = await svc.ListIssuePagesAsync(_org, _site, _job, issue.Id, null, null, 1, 10);
        affected.TotalCount.Should().Be(2);
        affected.Items.Select(a => a.Url).Should().BeEquivalentTo("https://example.com/b", "https://example.com/c");
        affected.Items.Should().OnlyContain(a => a.Actual != null && a.Indexability == "Indexable");

        await svc.Invoking(s => s.GetIssueAsync(_org, _site, _job, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.ListIssuePagesAsync(_org, _site, _job, Guid.NewGuid(), null, null, 1, 10)).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task UpdateIssueStatus_FixedIsUnifiedForTheRule_IgnoredThisRunStaysPerAudit_AndTheTabShowsIt()
    {
        var svc = await AnalyzedAsync();
        var filter = new MetadataIssueFilter(null, null, null, null, null, "META-002");
        var issue = (await svc.ListIssuesAsync(_org, _site, _job, filter, 1, 10)).Items.Single();

        // GAP-24: the GAP-18 workflow is called for the rule, with the actor; the tab and the detail show the unified status.
        var fixedResult = await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "fixed");
        fixedResult.Status.Should().Be("Fixed");
        fixedResult.UpdatedFindings.Should().Be(2);
        _issueStatus.Calls.Should().ContainSingle().Which.Should().Be((_org, _user, _site, IssueStatusTarget.ForRule("META-002"), "Fixed"));
        (await svc.ListIssuesAsync(_org, _site, _job, filter with { Status = "Fixed" }, 1, 10)).Items.Should().ContainSingle();
        (await svc.GetIssueAsync(_org, _site, _job, issue.Id)).Issue.Status.Should().Be("Fixed");

        // IgnoredThisRun is this audit's overlay only; it changes no finding and does not call the unified workflow.
        (await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "IgnoredThisRun")).UpdatedFindings.Should().Be(0);
        _runStatuses.Rows.Should().ContainKey((_org, _site, _job, AuditIssueModules.Metadata, "META-002"));
        _issueStatus.Calls.Should().ContainSingle();
        (await svc.ListIssuesAsync(_org, _site, _job, filter, 1, 10)).Items.Single().Status.Should().Be("IgnoredThisRun");

        // A website-wide status replaces the overlay.
        await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Open");
        _runStatuses.Rows.Should().BeEmpty();
        (await svc.ListIssuesAsync(_org, _site, _job, filter, 1, 10)).Items.Single().Status.Should().Be("Open");
    }

    [Fact]
    public async Task UpdateIssueStatus_RejectsResolved_UnknownIssueAndOtherTenantAre404_AndIgnoredRuleRefusesIgnoredThisRun()
    {
        var svc = await AnalyzedAsync();
        var issue = (await svc.ListIssuesAsync(_org, _site, _job, new MetadataIssueFilter(null, null, null, null, null, "META-001"), 1, 10)).Items.Single();

        await svc.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Resolved")).Should().ThrowAsync<ValidationException>();
        await svc.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, Guid.NewGuid(), "Open")).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.UpdateIssueStatusAsync(Guid.NewGuid(), _user, _site, _job, issue.Id, "Open")).Should().ThrowAsync<NotFoundException>();

        await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Ignored");
        (await svc.GetIssueAsync(_org, _site, _job, issue.Id)).Issue.Status.Should().Be("Ignored");
        await svc.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "IgnoredThisRun")).Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Export_AppliesTheSameFiltersAsTheList_AndEscapesFormulaCells()
    {
        var svc = await AnalyzedAsync();

        var filtered = await ExportAsync(svc, MetadataExportScopes.Pages, new MetadataPageFilter(null, null, null, "Metadata", null));
        filtered.Should().HaveCount(4, "header + the three pages with metadata issues");
        filtered.Should().Contain(l => l.Contains("https://example.com/a")).And.NotContain(l => l.Contains("https://example.com/e"));

        var formula = await ExportAsync(svc, MetadataExportScopes.Pages, new MetadataPageFilter("cmd", null, null, null, null));
        formula.Should().Contain(l => l.Contains("'=cmd"));

        await svc.Invoking(s => s.PrepareExportAsync(_org, _site, _job, "nope", new MetadataPageFilter(null, null, null, null, null),
            new MetadataIssueFilter(null, null, null, null, null, null))).Should().ThrowAsync<ValidationException>();
    }

    private async Task<string[]> ExportAsync(MetadataAnalysisService svc, string scope, MetadataPageFilter pages)
    {
        var export = await svc.PrepareExportAsync(_org, _site, _job, scope, pages, new MetadataIssueFilter(null, null, null, null, null, null));
        using var ms = new MemoryStream();
        await export.WriteAsync(ms, CancellationToken.None);
        return Encoding.UTF8.GetString(ms.ToArray()).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
    }

    private sealed class FakeMetadataRepo : IMetadataAnalysisRepository
    {
        private readonly Guid _org, _site, _job;
        public readonly List<MetadataPageRow> Pages = new();
        public readonly List<MetadataEvaluationRow> Evaluations = new();
        public readonly Dictionary<string, string> Findings = new();
        public int Upserts;

        /// <summary>GAP-24: mirrored finding status per rule (0 open, 2 ignored) and the unified status per rule, written by FakeIssueStatusService.</summary>
        public readonly Dictionary<string, int> FindingStatuses = new();
        public readonly Dictionary<string, string> ReviewStatuses = new();

        public int MirrorRuleStatus(string ruleCode, int status)
        {
            FindingStatuses[ruleCode] = status;
            return Findings.Values.Count(r => r == ruleCode);
        }

        public FakeMetadataRepo(Guid org, Guid site, Guid job) => (_org, _site, _job) = (org, site, job);

        public Task<IReadOnlyList<MetadataPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, bool includeJson,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MetadataPageRow>>(Pages.OrderBy(p => p.Url, StringComparer.Ordinal).Take(max).ToList());

        public Task<IReadOnlyList<MetadataPageRow>> LoadPageBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string? afterUrl, Guid? afterId,
            int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MetadataPageRow>>(Pages.OrderBy(p => p.Url, StringComparer.Ordinal)
                .Where(p => afterUrl is null || string.CompareOrdinal(p.Url, afterUrl) > 0).Take(take).ToList());

        public Task<IReadOnlyList<MetadataPageRow>> LoadPagesByIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid> pageIds,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MetadataPageRow>>(Pages.Where(p => pageIds.Contains(p.CrawlPageId)).ToList());

        public Task<int> CountExtractedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Pages.Count(p => p.ExtractionStatus == 1));

        public Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
            CancellationToken ct = default)
        {
            var active = Evaluations.FirstOrDefault(e => e.Status is "Pending" or "Running");
            if (active is not null) return Task.FromResult((active.Id, false));
            var row = new MetadataEvaluationRow { Id = Guid.NewGuid(), CrawlJobId = crawlJobId, RuleSetVersion = ruleSetVersion, Status = "Pending", RequestedAt = now };
            Evaluations.Add(row);
            return Task.FromResult((row.Id, true));
        }

        public Task<MetadataWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default)
        {
            var next = Evaluations.FirstOrDefault(e => e.Status == "Pending");
            if (next is null) return Task.FromResult<MetadataWorkItem?>(null);
            next.Status = "Running";
            return Task.FromResult<MetadataWorkItem?>(new MetadataWorkItem { Id = next.Id, OrganizationId = _org, WebsiteId = _site, CrawlJobId = _job });
        }

        public Task CompleteAsync(Guid evaluationId, string status, int pagesAnalyzed, int metadataIssues, int headingIssues, string resultsJson,
            DateTimeOffset completedAt, CancellationToken ct = default)
        {
            var e = Evaluations.Single(x => x.Id == evaluationId);
            (e.Status, e.PagesAnalyzed, e.MetadataIssues, e.HeadingIssues, e.ResultsJson, e.CompletedAt) =
                (status, pagesAnalyzed, metadataIssues, headingIssues, resultsJson, completedAt);
            return Task.CompletedTask;
        }

        public Task FailAsync(Guid evaluationId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default)
        {
            Evaluations.Single(x => x.Id == evaluationId).Status = "Failed";
            return Task.CompletedTask;
        }

        private static bool Done(MetadataEvaluationRow e) => e.Status is "Completed" or "CompletedWithErrors";

        public Task<MetadataEvaluationRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Evaluations.Where(e => Done(e) && e.CrawlJobId == crawlJobId).OrderByDescending(e => e.CompletedAt).FirstOrDefault());

        public Task<MetadataEvaluationRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Evaluations.FirstOrDefault(e => e.Status is "Pending" or "Running"));

        public Task<IReadOnlyList<MetadataEvaluationRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MetadataEvaluationRow>>(Evaluations.Where(Done).GroupBy(e => e.CrawlJobId)
                .Select(g => g.OrderByDescending(e => e.CompletedAt).First()).Take(take).ToList());

        public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity,
            string url, string? evidence, string description, string fingerprint, CancellationToken ct = default)
        {
            Upserts++;
            Findings[fingerprint] = ruleCode; // MERGE semantics: unique per fingerprint
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<MetadataFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<MetadataFindingDateRow>>(Array.Empty<MetadataFindingDateRow>());

        public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OnPageRuleStatusRow>>(organizationId != _org || websiteId != _site
                ? Array.Empty<OnPageRuleStatusRow>()
                : Findings.Values.GroupBy(r => r).Select(g =>
                {
                    var ignored = FindingStatuses.GetValueOrDefault(g.Key) == 2;
                    return new OnPageRuleStatusRow
                    {
                        RuleCode = g.Key, OpenCount = ignored ? 0 : g.Count(), IgnoredCount = ignored ? g.Count() : 0, ReviewStatus = ReviewStatuses.GetValueOrDefault(g.Key)
                    };
                }).ToList());
    }
}
