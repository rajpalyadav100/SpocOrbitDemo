using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Content;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Content;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;
using static SpocOrbit.Platform.Tests.TestSupport.ContentTestData;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-006: tenant/audit scoping, run guards and idempotent submission, audit-scoped counts, extraction failures and legacy facts never reported
/// as thin, rerun without duplicate findings or page rows, partial failure, status update, evidence excerpts and the filtered, escaped CSV export
/// (in-memory fakes).</summary>
public sealed class ContentAnalysisServiceTests
{
    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _job = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakeContentRepo _repo;
    private readonly FakeCrawlRunRepo _runs = new();

    private readonly FakeIssueStatusService _issueStatus;
    private readonly FakeAuditIssueRunStatusRepo _runStatuses = new();

    public ContentAnalysisServiceTests()
    {
        _repo = new FakeContentRepo(_org, _site, _job);
        _issueStatus = new FakeIssueStatusService(_repo.ReviewStatuses, (rule, status) => _repo.SetRuleStatusAsync(_org, _site, rule, status).Result);
    }

    private ContentAnalysisService Service(CrawlJobStatus status = CrawlJobStatus.Completed)
    {
        _runs.Jobs.Add(new CrawlJobRow { Id = _job, WebsiteId = _site, OrganizationId = _org, Status = (int)status });
        var rules = new IContentRule[] { new ThinContentRule(), new LowContentDepthRule(), new DuplicateMainContentRule(), new SimilarContentRule() };
        return new ContentAnalysisService(_repo, _runs, new FakeWebsiteRepo(_org, _site),
            new ContentRuleEngine(rules, NullLogger<ContentRuleEngine>.Instance), new ContentAnalysisOptions(), new FixedClock(),
            NullLogger<ContentAnalysisService>.Instance, _issueStatus, _runStatuses);
    }

    private const string H1 = "[{\"level\":1,\"text\":\"h\"}]";

    private static ContentPageRow Row(string path, string? text, int extraction = 1, string? title = "T") => new()
    {
        CrawlPageId = Guid.NewGuid(), Url = "https://example.com" + path, CrawlStatus = 1, StatusCode = 200, ExtractionStatus = extraction, PageTitle = title,
        Language = "en", MainContentText = text, HeadingsJson = H1, ContentType = "text/html", FetchedAt = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero)
    };

    /// <summary>/a thin, /b and /c identical, /d extraction failed, /e unique and long, /f facts from the old extractor (no main text).</summary>
    private void SeedPages()
    {
        _repo.Pages.Add(Row("/a", Words(20, "a")));
        _repo.Pages.Add(Row("/b", Words(250, "b")));
        _repo.Pages.Add(Row("/c", Words(250, "b")));
        _repo.Pages.Add(Row("/d", null, extraction: 2));
        _repo.Pages.Add(Row("/e", Words(300, "e"), title: "=cmd"));
        _repo.Pages.Add(Row("/f", null));
    }

    private async Task<ContentAnalysisService> AnalyzedAsync()
    {
        var svc = Service();
        SeedPages();
        await svc.RunAsync(_org, _site, _job);
        (await svc.ProcessPendingAsync(TimeSpan.FromMinutes(5))).Should().Be(1);
        return svc;
    }

    private static readonly ContentIssueFilter AllIssues = new(null, null, null, null, null);

    [Fact]
    public async Task Calls_AreTenantAndAuditScoped_OtherTenantWebsiteOrAuditGets404()
    {
        var svc = Service();

        await svc.Invoking(s => s.RunAsync(Guid.NewGuid(), _site, _job)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetSummaryAsync(_org, Guid.NewGuid(), _job)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetSummaryAsync(_org, _site, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.ListIssuesAsync(Guid.NewGuid(), _site, _job, AllIssues, 1, 10)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.UpdateIssueStatusAsync(Guid.NewGuid(), _user, _site, _job, Guid.NewGuid(), "Ignored")).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetIssueAsync(_org, _site, Guid.NewGuid(), Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Run_RejectsAnIncompleteAuditAndOneWithoutMainContent_AndIsIdempotentWhileQueued()
    {
        var running = Service(CrawlJobStatus.Running);
        await running.Invoking(s => s.RunAsync(_org, _site, _job)).Should().ThrowAsync<ConflictException>();

        _runs.Jobs.Clear();
        var svc = Service();
        await svc.Invoking(s => s.RunAsync(_org, _site, _job)).Should().ThrowAsync<ConflictException>("no page has main content yet");

        SeedPages();
        var first = await svc.RunAsync(_org, _site, _job);
        var second = await svc.RunAsync(_org, _site, _job);

        first.AlreadyInProgress.Should().BeFalse();
        second.AlreadyInProgress.Should().BeTrue();
        second.RunId.Should().Be(first.RunId);
        _repo.Runs.Should().ContainSingle();
    }

    [Fact]
    public async Task Analysis_CountsOnlyAvailableContent_NeverReportsFailuresOrLegacyFactsAsThin_AndSummaryMatchesTheSnapshot()
    {
        var svc = await AnalyzedAsync();

        var summary = await svc.GetSummaryAsync(_org, _site, _job);
        summary.Status.Should().Be("Completed");
        summary.TotalPagesAnalyzed.Should().Be(4, "failed extraction and facts without main text are not analyzed");
        summary.PagesNotAnalyzed.Should().Be(2);
        summary.PagesAwaitingReextraction.Should().Be(1);
        summary.ThinContentPages.Should().Be(1, "only /a is thin");
        summary.SimilarityCandidates.Should().Be(1, "/b and /c are identical");
        summary.RelevanceStatus.Should().Be("Unavailable");
        summary.IssuesByCategory.Select(c => c.Category).Should().Contain("Duplication & Similarity");
        summary.IssuesBySeverity.Should().ContainKey("Error");
        summary.QualityDistribution.Good.Should().BeGreaterThan(0);

        var issues = await svc.ListIssuesAsync(_org, _site, _job, AllIssues, 1, 20);
        issues.Items.Single(i => i.RuleCode == "CONTENT-001").AffectedPages.Should().Be(1);
        issues.Items.Single(i => i.RuleCode == "CONTENT-009").AffectedPages.Should().Be(2);
        issues.Items.Single(i => i.RuleCode == "CONTENT-001").Status.Should().Be("Open");

        var pages = await svc.ListPagesAsync(_org, _site, _job, new ContentPageFilter(null, "Failed", null, null), 1, 10);
        pages.Items.Should().ContainSingle().Which.Status.Should().Be("Failed");
        (await svc.ListPagesAsync(_org, _site, _job, new ContentPageFilter(null, "NotAnalyzed", null, null), 1, 10)).Items.Should().ContainSingle()
            .Which.Url.Should().EndWith("/f");

        var similarity = await svc.ListSimilarityAsync(_org, _site, _job, new ContentSimilarityFilter(null, null, null), 1, 10);
        similarity.Items.Should().ContainSingle().Which.Kind.Should().Be("Identical");
    }

    [Fact]
    public async Task Rerun_CreatesANewSnapshotButNeverDuplicatesFindingsOrPageRows()
    {
        var svc = await AnalyzedAsync();
        var findings = _repo.Findings.Count;
        var pageRows = _repo.PageAnalyses.Count;

        await svc.RunAsync(_org, _site, _job);
        (await svc.ProcessPendingAsync(TimeSpan.FromMinutes(5))).Should().Be(1);

        _repo.Runs.Count(r => r.Status == "Completed").Should().Be(2);
        _repo.Findings.Count.Should().Be(findings).And.BeGreaterThan(0);
        _repo.PageAnalyses.Count.Should().Be(pageRows).And.Be(6, "one row per page and analysis version, including pages that were not analyzed");
        _repo.Upserts.Should().Be(findings * 2, "each run upserts, the unique fingerprint prevents duplicates");
    }

    [Fact]
    public async Task APersistenceFailureInOneRule_CompletesWithErrors_AndTheOtherRulesStillPersist()
    {
        _repo.FailRule = "CONTENT-001";
        var svc = await AnalyzedAsync();

        _repo.Runs.Single().Status.Should().Be("CompletedWithErrors");
        _repo.Findings.Values.Select(f => f.Rule).Should().Contain("CONTENT-009").And.NotContain("CONTENT-001");
        (await svc.GetSummaryAsync(_org, _site, _job)).Status.Should().Be("CompletedWithErrors");
    }

    [Fact]
    public async Task IssueDetail_ReturnsEvidenceExcerptsAndHistory_AndAnUnknownIssueIs404()
    {
        var svc = await AnalyzedAsync();
        var issue = (await svc.ListIssuesAsync(_org, _site, _job, new ContentIssueFilter(null, null, null, null, "CONTENT-009"), 1, 10)).Items.Single();

        var detail = await svc.GetIssueAsync(_org, _site, _job, issue.Id);
        detail.Issue.RuleCode.Should().Be("CONTENT-009");
        detail.RuleVersion.Should().Be(ContentRuleCatalog.Version);
        detail.Recommendation.Recommendation.Should().NotBeNullOrWhiteSpace();
        detail.History.Should().ContainSingle();
        (await svc.ListIssueHistoryAsync(_org, _site, _job, issue.Id)).Should().ContainSingle();

        var affected = await svc.ListIssuePagesAsync(_org, _site, _job, issue.Id, null, 1, 10);
        affected.TotalCount.Should().Be(2);
        affected.Items.Should().OnlyContain(a => a.RelatedUrl != null && a.Similarity == 1.0);

        var evidence = await svc.GetIssueEvidenceAsync(_org, _site, _job, issue.Id);
        evidence.Note.Should().Contain("candidate for review");
        evidence.Items.Should().OnlyContain(i => i.PrimarySample != null && i.RelatedSample != null && i.PrimarySample.Length <= 300);

        await svc.Invoking(s => s.GetIssueAsync(_org, _site, _job, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetIssueEvidenceAsync(_org, _site, _job, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task UpdateStatus_DelegatesToTheUnifiedStatus_RejectsResolved_AndIsReflectedInTheIssueList()
    {
        var svc = await AnalyzedAsync();
        var thin = (await svc.ListIssuesAsync(_org, _site, _job, new ContentIssueFilter(null, null, null, null, "CONTENT-001"), 1, 10)).Items.Single();

        await svc.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "Resolved")).Should().ThrowAsync<ValidationException>();

        var ignored = await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "Ignored");
        ignored.Status.Should().Be("Ignored");
        ignored.FindingsUpdated.Should().Be(1);
        // GAP-18: one rule-wide call to the unified workflow, with the acting user.
        _issueStatus.Calls.Should().ContainSingle().Which.Should().Be((_org, _user, _site, IssueStatusTarget.ForRule("CONTENT-001"), "Ignored"));
        (await svc.ListIssuesAsync(_org, _site, _job, new ContentIssueFilter(null, null, "Ignored", null, null), 1, 10)).Items
            .Should().ContainSingle().Which.RuleCode.Should().Be("CONTENT-001");

        // GAP-18: a status set elsewhere (InReview) shows in this tab too.
        (await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "InReview")).Status.Should().Be("InReview");
        (await svc.ListIssuesAsync(_org, _site, _job, new ContentIssueFilter(null, null, "InReview", null, null), 1, 10)).Items
            .Should().ContainSingle().Which.RuleCode.Should().Be("CONTENT-001");

        (await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "open")).Status.Should().Be("Open");

        // Another run must not reopen what the user ignored.
        await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "Ignored");
        await svc.RunAsync(_org, _site, _job);
        await svc.ProcessPendingAsync(TimeSpan.FromMinutes(5));
        (await svc.ListIssuesAsync(_org, _site, _job, new ContentIssueFilter(null, null, "Ignored", null, null), 1, 10)).Items.Should().ContainSingle();
    }

    [Fact]
    public async Task UpdateStatus_IgnoredThisRunStaysPerAudit_IsShownInTheTab_AndAWebsiteWideStatusReplacesIt()
    {
        var svc = await AnalyzedAsync();
        var filter = new ContentIssueFilter(null, null, null, null, "CONTENT-001");
        var thin = (await svc.ListIssuesAsync(_org, _site, _job, filter, 1, 10)).Items.Single();

        // GAP-34: the overlay is stored for this audit only; it changes no finding and does not call the unified workflow.
        var result = await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "ignoredthisrun");
        result.Status.Should().Be("IgnoredThisRun");
        result.FindingsUpdated.Should().Be(0);
        _runStatuses.Rows.Should().ContainKey((_org, _site, _job, AuditIssueModules.ContentAnalysis, "CONTENT-001"));
        _issueStatus.Calls.Should().BeEmpty();
        (await svc.ListIssuesAsync(_org, _site, _job, filter with { Status = "IgnoredThisRun" }, 1, 10)).Items.Should().ContainSingle();
        (await svc.GetIssueAsync(_org, _site, _job, thin.Id)).Issue.Status.Should().Be("IgnoredThisRun");
        (await svc.GetSummaryAsync(_org, _site, _job)).IssuesByStatus.Should().ContainKey("IgnoredThisRun");

        // A website-wide status replaces the overlay.
        await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "Open");
        _runStatuses.Rows.Should().BeEmpty();
        (await svc.ListIssuesAsync(_org, _site, _job, filter, 1, 10)).Items.Single().Status.Should().Be("Open");

        // A rule ignored for the whole website refuses Ignore This Run.
        await svc.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "Ignored");
        await svc.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, thin.Id, "IgnoredThisRun")).Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Export_AppliesTheSameFiltersAsTheList_AndEscapesFormulaCells()
    {
        var svc = await AnalyzedAsync();

        var all = await ExportAsync(svc, ContentExportScopes.Pages, new ContentPageFilter(null, "Analyzed", null, null));
        all.Should().HaveCount(5, "header + the four analyzed pages");
        all.Should().Contain(l => l.Contains("'=cmd")).And.NotContain(l => l.Contains("https://example.com/f"));

        var issues = await ExportAsync(svc, ContentExportScopes.Issues, new ContentPageFilter(null, null, null, null), new ContentIssueFilter(null, "Error", null, null, null));
        issues.Should().OnlyContain(l => l.StartsWith("Rule Code") || l.Contains(",Error,"));

        await svc.Invoking(s => s.PrepareExportAsync(_org, _site, _job, "nope", new ContentPageFilter(null, null, null, null), AllIssues))
            .Should().ThrowAsync<ValidationException>();
        await Service().Invoking(s => s.PrepareExportAsync(Guid.NewGuid(), _site, _job, "pages", new ContentPageFilter(null, null, null, null), AllIssues))
            .Should().ThrowAsync<NotFoundException>();
    }

    private async Task<string[]> ExportAsync(ContentAnalysisService svc, string scope, ContentPageFilter pages, ContentIssueFilter? issues = null)
    {
        var export = await svc.PrepareExportAsync(_org, _site, _job, scope, pages, issues ?? AllIssues);
        using var ms = new MemoryStream();
        await export.WriteAsync(ms, CancellationToken.None);
        return Encoding.UTF8.GetString(ms.ToArray()).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
    }

    private sealed class FakeContentRepo : IContentAnalysisRepository
    {
        private readonly Guid _org, _site, _job;
        public readonly List<ContentPageRow> Pages = new();
        public readonly List<ContentRunRow> Runs = new();
        public readonly Dictionary<string, (string Rule, int Status)> Findings = new();
        public readonly Dictionary<(Guid Page, string Version), ContentPageAnalysisRow> PageAnalyses = new();
        public string? FailRule;
        public int Upserts;

        public FakeContentRepo(Guid org, Guid site, Guid job) => (_org, _site, _job) = (org, site, job);

        public Task<IReadOnlyList<ContentPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, bool includeText,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ContentPageRow>>(Pages.OrderBy(p => p.Url, StringComparer.Ordinal).Take(max).ToList());

        public Task<IReadOnlyList<ContentPageRow>> LoadPageBatchAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string? afterUrl, Guid? afterId,
            int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ContentPageRow>>(Pages.OrderBy(p => p.Url, StringComparer.Ordinal)
                .Where(p => afterUrl is null || string.CompareOrdinal(p.Url, afterUrl) > 0).Take(take).ToList());

        public Task<IReadOnlyList<ContentPageRow>> LoadPagesByIdsAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, IReadOnlyList<Guid> pageIds,
            bool includeText, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ContentPageRow>>(Pages.Where(p => pageIds.Contains(p.CrawlPageId)).ToList());

        public Task<int> CountPagesWithMainContentAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Pages.Count(p => p.ExtractionStatus == 1 && p.MainContentText != null));

        public Task<(Guid Id, bool Created)> TryEnqueueAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, DateTimeOffset now, string ruleSetVersion,
            CancellationToken ct = default)
        {
            var active = Runs.FirstOrDefault(e => e.Status is "Pending" or "Running");
            if (active is not null) return Task.FromResult((active.Id, false));
            var row = new ContentRunRow { Id = Guid.NewGuid(), CrawlJobId = crawlJobId, RuleSetVersion = ruleSetVersion, Status = "Pending", RequestedAt = now };
            Runs.Add(row);
            return Task.FromResult((row.Id, true));
        }

        public Task<ContentWorkItem?> ClaimNextAsync(DateTimeOffset now, DateTimeOffset leaseCutoff, CancellationToken ct = default)
        {
            var next = Runs.FirstOrDefault(e => e.Status == "Pending");
            if (next is null) return Task.FromResult<ContentWorkItem?>(null);
            next.Status = "Running";
            return Task.FromResult<ContentWorkItem?>(new ContentWorkItem { Id = next.Id, OrganizationId = _org, WebsiteId = _site, CrawlJobId = _job });
        }

        public Task CompleteAsync(Guid runId, string status, int pagesAnalyzed, int issueCount, string resultsJson, DateTimeOffset completedAt,
            CancellationToken ct = default)
        {
            var e = Runs.Single(x => x.Id == runId);
            (e.Status, e.PagesAnalyzed, e.IssueCount, e.ResultsJson, e.CompletedAt) = (status, pagesAnalyzed, issueCount, resultsJson, completedAt);
            return Task.CompletedTask;
        }

        public Task FailAsync(Guid runId, string errorCode, DateTimeOffset completedAt, CancellationToken ct = default)
        {
            Runs.Single(x => x.Id == runId).Status = "Failed";
            return Task.CompletedTask;
        }

        private static bool Done(ContentRunRow e) => e.Status is "Completed" or "CompletedWithErrors";

        public Task<ContentRunRow?> GetLatestCompletedAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Runs.Where(e => Done(e) && e.CrawlJobId == crawlJobId).OrderByDescending(e => e.CompletedAt).FirstOrDefault());

        public Task<ContentRunRow?> GetActiveAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Runs.FirstOrDefault(e => e.Status is "Pending" or "Running"));

        public Task<IReadOnlyList<ContentRunRow>> ListLatestPerAuditAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ContentRunRow>>(Runs.Where(Done).GroupBy(e => e.CrawlJobId)
                .Select(g => g.OrderByDescending(e => e.CompletedAt).First()).Take(take).ToList());

        public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity,
            string url, string? evidence, string description, string fingerprint, CancellationToken ct = default)
        {
            if (ruleCode == FailRule) throw new InvalidOperationException("db down");
            Upserts++;
            // MERGE semantics: unique per fingerprint; a recurring finding keeps its (possibly ignored) status.
            Findings[fingerprint] = (ruleCode, Findings.TryGetValue(fingerprint, out var cur) ? cur.Status : 0);
            return Task.CompletedTask;
        }

        public Task UpsertPageAnalysesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string analysisVersion, IReadOnlyList<ContentPageAnalysisRow> rows,
            DateTimeOffset now, CancellationToken ct = default)
        {
            foreach (var r in rows) PageAnalyses[(r.CrawlPageId, analysisVersion)] = r;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ContentFindingDateRow>> ListFindingDatesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ContentFindingDateRow>>(Array.Empty<ContentFindingDateRow>());

        public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OnPageRuleStatusRow>>(Findings.Values.GroupBy(f => f.Rule).Select(g => new OnPageRuleStatusRow
            {
                RuleCode = g.Key, OpenCount = g.Count(f => f.Status == 0), ResolvedCount = g.Count(f => f.Status == 1), IgnoredCount = g.Count(f => f.Status == 2),
                ReviewStatus = ReviewStatuses.GetValueOrDefault(g.Key)
            }).ToList());

        /// <summary>GAP-18: unified status by rule code, written by <see cref="FakeIssueStatusService"/>.</summary>
        public Dictionary<string, string> ReviewStatuses { get; } = new();

        public Task<int> SetRuleStatusAsync(Guid organizationId, Guid websiteId, string ruleCode, int status, CancellationToken ct = default)
        {
            var keys = Findings.Where(f => f.Value.Rule == ruleCode && f.Value.Status is 0 or 2).Select(f => f.Key).ToList();
            foreach (var k in keys) Findings[k] = (ruleCode, status);
            return Task.FromResult(keys.Count);
        }
    }
}
