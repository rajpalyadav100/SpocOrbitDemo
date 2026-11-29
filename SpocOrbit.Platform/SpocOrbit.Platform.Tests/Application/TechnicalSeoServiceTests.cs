using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Technical;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-004: tenant scoping, evaluation guards, dedupe/versioning of persisted findings, rule isolation, configuration and summary accuracy (in-memory fakes).</summary>
public sealed class TechnicalSeoServiceTests
{
    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _job = Guid.NewGuid();
    private readonly FakeTechnicalRepo _repo = new();
    private readonly FakeCrawlRunRepo _runs = new();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakeAuditIssueRunStatusRepo _runStatuses = new();
    private readonly FakeIssueStatusService _issueStatus;

    public TechnicalSeoServiceTests() => _issueStatus = new FakeIssueStatusService(_repo.ReviewStatuses, _repo.MirrorRuleStatus);

    private TechnicalSeoService Service(CrawlJobStatus status = CrawlJobStatus.Completed, params ITechnicalRule[] extraRules)
    {
        _runs.Jobs.Add(new CrawlJobRow { Id = _job, WebsiteId = _site, OrganizationId = _org, Status = (int)status });
        var rules = new ITechnicalRule[] { new MissingTitleTechRule(), new DuplicateTitleTechRule() }.Concat(extraRules);
        return new TechnicalSeoService(_repo, _runs, new FakeWebsiteRepo(_org, _site),
            new TechnicalRuleEngine(rules, NullLogger<TechnicalRuleEngine>.Instance), new FixedClock(), NullLogger<TechnicalSeoService>.Instance,
            _runStatuses, _issueStatus);
    }

    private void SeedPages()
    {
        _repo.Pages.Add(PageRow("/a", title: null));
        _repo.Pages.Add(PageRow("/b", title: "Dup"));
        _repo.Pages.Add(PageRow("/c", title: "dup"));
    }

    private static TechnicalPageRow PageRow(string path, string? title) => new()
    {
        CrawlPageId = Guid.NewGuid(), Url = "https://example.com" + path, CrawlStatus = 1, StatusCode = 200, ExtractionStatus = 1, PageTitle = title,
        MetaDescription = "m", CanonicalUrl = "https://example.com" + path, HeadingsJson = "[{\"level\":1,\"text\":\"h\",\"order\":1}]"
    };

    [Fact]
    public async Task Reads_AreTenantAndWebsiteScoped_OtherTenantOrWebsiteGets404()
    {
        var svc = Service();

        await svc.Invoking(s => s.GetSummaryAsync(Guid.NewGuid(), _site, null)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.GetSummaryAsync(_org, Guid.NewGuid(), null)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.EvaluateAsync(_org, _site, Guid.NewGuid(), null, false)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.ListPageAnalysisAsync(Guid.NewGuid(), _site, _job, "indexability", null, null, false, 1, 10)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.ListRulesAsync(Guid.NewGuid(), _site)).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Evaluate_RejectsAnAuditThatIsNotCompleted_AndOneWithoutExtractedFacts()
    {
        await Service(CrawlJobStatus.Running).Invoking(s => s.EvaluateAsync(_org, _site, _job, null, false)).Should().ThrowAsync<ConflictException>();

        _runs.Jobs.Clear();
        await Service().Invoking(s => s.EvaluateAsync(_org, _site, _job, null, false)).Should().ThrowAsync<ConflictException>(); // no pages seeded
    }

    [Fact]
    public async Task Evaluate_PersistsVersionedFindings_AndCountsComeFromTheFindings()
    {
        SeedPages();

        var r = await Service().EvaluateAsync(_org, _site, _job, new[] { "TECH-001", "TECH-002" }, false);

        (r.Status, r.RulesEvaluated, r.PagesAnalyzed).Should().Be(("Completed", 2, 3));
        (r.TotalIssues, r.Errors, r.Warnings, r.Info).Should().Be((3, 1, 2, 0)); // TECH-001 x1 (Error), TECH-002 x2 (Warning)
        _repo.Findings.Values.Should().OnlyContain(f => f.RuleVersion == "1.0" && f.Evidence.Length > 0 && f.Url.StartsWith("https://example.com"));
        _repo.Findings.Values.Select(f => f.RuleCode).Should().BeEquivalentTo("TECH-001", "TECH-002", "TECH-002");
    }

    [Fact]
    public async Task Evaluate_RerunNeverDuplicatesFindings_AndWithoutForceReturnsTheExistingEvaluation()
    {
        SeedPages();
        var svc = Service();

        await svc.EvaluateAsync(_org, _site, _job, null, false);
        var again = await svc.EvaluateAsync(_org, _site, _job, null, false);
        again.AlreadyEvaluated.Should().BeTrue();
        _repo.Evaluations.Should().HaveCount(1);

        var findingsBefore = _repo.Findings.Count;
        var forced = await svc.EvaluateAsync(_org, _site, _job, null, true);

        forced.AlreadyEvaluated.Should().BeFalse();
        _repo.Evaluations.Should().HaveCount(2);
        _repo.Findings.Count.Should().Be(findingsBefore); // same fingerprints => same active findings
        _repo.Upserts.Should().BeGreaterThan(findingsBefore);
    }

    [Fact]
    public async Task Evaluate_OneRuleThrowing_DoesNotStopTheOthers()
    {
        SeedPages();
        _repo.Rules.Add(RuleRow("TECH-099", SeoSeverity.Error));

        var r = await Service(CrawlJobStatus.Completed, new ThrowingRule()).EvaluateAsync(_org, _site, _job, new[] { "TECH-001", "TECH-099" }, false);

        r.FailedRules.Should().Equal("TECH-099");
        r.Message.Should().Contain("TECH-099");
        (r.RulesEvaluated, r.TotalIssues).Should().Be((1, 1)); // TECH-001 survived, TECH-099 is not counted
    }

    [Fact]
    public async Task UpdateRule_WritesAnOrganizationOverride_AndRejectsUnsupportedSettings()
    {
        var svc = Service();

        // GAP-05: TECH-006 is superseded by LINK-005, so it can still be configured but only while disabled.
        var updated = await svc.UpdateRuleAsync(_org, _site, "tech-006", false, "Error", JsonDocument.Parse("{\"maxHops\":3}").RootElement);
        updated.CurrentSeverity.Should().Be("Error");
        updated.DefaultSeverity.Should().Be("Warning");
        updated.IsCustomized.Should().BeTrue();
        _repo.Overrides.Single().OrganizationId.Should().Be(_org);

        await svc.Invoking(s => s.UpdateRuleAsync(_org, _site, "TECH-001", true, null, JsonDocument.Parse("{\"x\":1}").RootElement))
            .Should().ThrowAsync<ValidationException>();
        await svc.Invoking(s => s.UpdateRuleAsync(_org, _site, "TECH-006", true, null, JsonDocument.Parse("{\"maxHops\":99}").RootElement))
            .Should().ThrowAsync<ValidationException>();
        await svc.Invoking(s => s.UpdateRuleAsync(_org, _site, "TECH-777", true, null, null)).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.UpdateRuleAsync(Guid.NewGuid(), _site, "TECH-001", true, null, null)).Should().ThrowAsync<NotFoundException>(); // other tenant
    }

    [Fact]
    public async Task UpdateRule_Tech014_AcceptsMaxDepthInRange_AndRejectsOtherSettings()
    {
        // GAP-35: maxDepth belongs to TECH-014 only (1..20); maxHops stays TECH-006's.
        _repo.Rules.Add(RuleRow("TECH-014", SeoSeverity.Info, "Links"));
        var svc = Service();

        await svc.UpdateRuleAsync(_org, _site, "TECH-014", true, null, JsonDocument.Parse("{\"maxDepth\":5}").RootElement);
        _repo.Overrides.Single(o => o.RuleCode == "TECH-014").ConfigurationJson.Should().Be("{\"maxDepth\":5}");

        await svc.Invoking(s => s.UpdateRuleAsync(_org, _site, "TECH-014", true, null, JsonDocument.Parse("{\"maxDepth\":21}").RootElement))
            .Should().ThrowAsync<ValidationException>();
        await svc.Invoking(s => s.UpdateRuleAsync(_org, _site, "TECH-014", true, null, JsonDocument.Parse("{\"maxHops\":2}").RootElement))
            .Should().ThrowAsync<ValidationException>();
        await svc.Invoking(s => s.UpdateRuleAsync(_org, _site, "TECH-006", false, null, JsonDocument.Parse("{\"maxDepth\":5}").RootElement))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task UpdateRule_SupersededRule_CannotBeEnabled_AndAnOverrideNeverReEnablesIt()
    {
        // GAP-05: V092 disables TECH-001 (owned by META-001); an override saved before the change must not turn it back on.
        _repo.Rules.Single(r => r.RuleCode == "TECH-001").IsEnabled = false;
        _repo.Overrides.Add(new FakeTechnicalRepo.OverrideEntry(_org, "TECH-001", true, null, null));
        var svc = Service();

        (await svc.GetRuleAsync(_org, _site, "TECH-001")).Enabled.Should().BeFalse();
        await svc.Invoking(s => s.UpdateRuleAsync(_org, _site, "TECH-001", true, null, null)).Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Summary_NotEvaluated_ReportsNoScore_AndEvaluatedMatchesTheSnapshot()
    {
        SeedPages();
        var svc = Service();

        var before = await svc.GetSummaryAsync(_org, _site, null);
        before.Status.Should().Be("NotEvaluated");
        before.TotalIssues.Should().Be(0);
        before.IndexabilityScore.Should().BeNull();

        await svc.EvaluateAsync(_org, _site, _job, new[] { "TECH-001", "TECH-002" }, false);
        var s = await svc.GetSummaryAsync(_org, _site, _job);
        var findings = await svc.ListFindingsAsync(_org, _site, _job, new TechnicalFindingFilter(null, "Warning", null, null, null), 1, 10);

        s.Status.Should().Be("Completed");
        s.TotalIssues.Should().Be(s.Errors + s.Warnings + s.Info).And.Be(3);
        s.Categories.Sum(c => c.Count).Should().Be(s.TotalIssues);
        s.Indexability.Sum(b => b.Pages).Should().Be(3);
        s.IndexabilityScoreNote.Should().Contain("heuristic");
        findings.Items.Should().ContainSingle().Which.AffectedPages.Should().Be(2);
        s.Trend.Should().ContainSingle();
    }

    // ---- GAP-24: finding status ----

    [Fact]
    public async Task UpdateFindingStatus_SetsTheRuleStatus_ShowsItInTheFindings_AndRejectsResolvedUnknownAndOtherTenant()
    {
        SeedPages();
        var svc = Service();
        await svc.EvaluateAsync(_org, _site, _job, new[] { "TECH-001", "TECH-002" }, false);
        var finding = (await svc.ListFindingsAsync(_org, _site, _job, NoFindingFilter with { RuleCode = "TECH-002" }, 1, 10)).Items.Single();

        var result = await svc.UpdateFindingStatusAsync(_org, _user, _site, _job, finding.Id, "InReview");
        (result.Status, result.UpdatedFindings).Should().Be(("InReview", 2));
        _issueStatus.Calls.Should().ContainSingle().Which.Should().Be((_org, _user, _site, IssueStatusTarget.ForRule("TECH-002"), "InReview"));
        (await svc.ListFindingsAsync(_org, _site, _job, NoFindingFilter with { Status = "InReview" }, 1, 10)).Items.Should().ContainSingle(f => f.RuleCode == "TECH-002");

        (await svc.UpdateFindingStatusAsync(_org, _user, _site, _job, finding.Id, "IgnoredThisRun")).Status.Should().Be("IgnoredThisRun");
        _runStatuses.Rows.Should().ContainKey((_org, _site, _job, AuditIssueModules.TechnicalSeo, "TECH-002"));

        await svc.Invoking(s => s.UpdateFindingStatusAsync(_org, _user, _site, _job, finding.Id, "Resolved")).Should().ThrowAsync<ValidationException>();
        await svc.Invoking(s => s.UpdateFindingStatusAsync(_org, _user, _site, _job, Guid.NewGuid(), "Open")).Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.UpdateFindingStatusAsync(Guid.NewGuid(), _user, _site, _job, finding.Id, "Open")).Should().ThrowAsync<NotFoundException>();
    }

    // ---- GAP-05: CSV export ----

    [Fact]
    public async Task Export_Findings_NeedsAnEvaluation_AndAppliesTheListFilters()
    {
        SeedPages();
        var svc = Service();

        await svc.Invoking(s => s.PrepareExportAsync(_org, _site, _job, TechnicalExportScopes.Findings, NoFindingFilter, null, null, false))
            .Should().ThrowAsync<ConflictException>();

        await svc.EvaluateAsync(_org, _site, _job, new[] { "TECH-001", "TECH-002" }, false);
        var lines = await ExportAsync(svc, TechnicalExportScopes.Findings, new TechnicalFindingFilter(null, "Warning", null, null, null));

        lines[0].Should().StartWith("Rule Code,Rule Name,Category,Severity,Affected Pages");
        lines.Should().HaveCount(2, "header + the one Warning rule");
        lines[1].Should().StartWith("TECH-002,").And.Contain(",Warning,2,Open,");
    }

    [Fact]
    public async Task Export_AnalysisScope_AppliesTheListSearch_AndEscapesFormulaCells()
    {
        SeedPages();
        var formula = PageRow("/d", "D");
        formula.CanonicalUrl = "=HYPERLINK(\"x\")";
        _repo.Pages.Add(formula);
        var svc = Service();

        var indexability = await ExportAsync(svc, TechnicalExportScopes.Indexability, NoFindingFilter, search: "/b");
        indexability[0].Should().Be("Page URL,Indexability,Source,Evidence,Robots,Canonical,Status Code");
        indexability.Should().HaveCount(2).And.Subject.Last().Should().StartWith("https://example.com/b,");

        var canonicals = await ExportAsync(svc, TechnicalExportScopes.Canonicals, NoFindingFilter);
        canonicals.Should().Contain(l => l.Contains("\"'=HYPERLINK(\"\"x\"\")\""));
    }

    [Fact]
    public async Task Export_OtherTenantGets404_AndUnsupportedScopeIsRejected()
    {
        SeedPages();
        var svc = Service();

        await svc.Invoking(s => s.PrepareExportAsync(Guid.NewGuid(), _site, _job, TechnicalExportScopes.Indexability, NoFindingFilter, null, null, false))
            .Should().ThrowAsync<NotFoundException>();
        await svc.Invoking(s => s.PrepareExportAsync(_org, _site, _job, TechnicalAnalysisKinds.Robots, NoFindingFilter, null, null, false))
            .Should().ThrowAsync<ValidationException>();
    }

    private static readonly TechnicalFindingFilter NoFindingFilter = new(null, null, null, null, null);

    private async Task<string[]> ExportAsync(TechnicalSeoService svc, string scope, TechnicalFindingFilter filter, string? search = null)
    {
        var export = await svc.PrepareExportAsync(_org, _site, _job, scope, filter, search, null, false);
        using var ms = new MemoryStream();
        await export.WriteAsync(ms, CancellationToken.None);
        return Encoding.UTF8.GetString(ms.ToArray()).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
    }

    // ---- fakes ----
    private static TechnicalRuleRow RuleRow(string code, SeoSeverity sev, string category = "Page Structure") => new()
    {
        RuleCode = code, RuleName = code + " name", Category = category, Description = "d", DefaultSeverity = (int)sev, RuleVersion = "1.0",
        IsEnabled = true, RecommendationTemplate = "fix " + code
    };

    private sealed class ThrowingRule : ITechnicalRule
    {
        public string RuleCode => "TECH-099";
        public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config) => throw new InvalidOperationException("boom");
    }

    private sealed record StoredFinding(string RuleCode, string RuleVersion, string Url, string Evidence);

    private sealed class FakeTechnicalRepo : ITechnicalSeoRepository
    {
        public int Upserts;
        public readonly List<TechnicalPageRow> Pages = new();
        public readonly List<TechnicalEvaluationRow> Evaluations = new();
        public readonly Dictionary<string, StoredFinding> Findings = new();
        public readonly List<OverrideEntry> Overrides = new();

        /// <summary>GAP-24: mirrored finding status per rule (0 open, 2 ignored) and the unified status per rule, written by FakeIssueStatusService.</summary>
        public readonly Dictionary<string, int> FindingStatuses = new();
        public readonly Dictionary<string, string> ReviewStatuses = new();

        public int MirrorRuleStatus(string ruleCode, int status)
        {
            FindingStatuses[ruleCode] = status;
            return Findings.Values.Count(f => f.RuleCode == ruleCode);
        }

        public Task<IReadOnlyList<OnPageRuleStatusRow>> ListRuleStatusesAsync(Guid organizationId, Guid websiteId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<OnPageRuleStatusRow>>(Findings.Values.GroupBy(f => f.RuleCode).Select(g =>
            {
                var ignored = FindingStatuses.GetValueOrDefault(g.Key) == 2;
                return new OnPageRuleStatusRow
                {
                    RuleCode = g.Key, OpenCount = ignored ? 0 : g.Count(), IgnoredCount = ignored ? g.Count() : 0, ReviewStatus = ReviewStatuses.GetValueOrDefault(g.Key)
                };
            }).ToList());

        public sealed record OverrideEntry(Guid OrganizationId, string RuleCode, bool IsEnabled, int? Severity, string? ConfigurationJson);

        public readonly List<TechnicalRuleRow> Rules = new()
        {
            RuleRow("TECH-001", SeoSeverity.Error), RuleRow("TECH-002", SeoSeverity.Warning),
            RuleRow("TECH-006", SeoSeverity.Warning, "Canonical & Redirects")
        };

        public Task<IReadOnlyList<TechnicalRuleRow>> ListRuleDefinitionsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TechnicalRuleRow>>(Rules.ToList());

        public Task<IReadOnlyList<TechnicalRuleOverrideRow>> ListOverridesAsync(Guid organizationId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TechnicalRuleOverrideRow>>(Overrides.Where(o => o.OrganizationId == organizationId)
                .Select(o => new TechnicalRuleOverrideRow { RuleCode = o.RuleCode, IsEnabled = o.IsEnabled, Severity = o.Severity, ConfigurationJson = o.ConfigurationJson }).ToList());

        public Task UpsertOverrideAsync(Guid organizationId, string ruleCode, bool isEnabled, int? severity, string? configurationJson, DateTimeOffset now,
            CancellationToken ct = default)
        {
            Overrides.RemoveAll(o => o.OrganizationId == organizationId && o.RuleCode == ruleCode);
            Overrides.Add(new OverrideEntry(organizationId, ruleCode, isEnabled, severity, configurationJson));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<TechnicalPageRow>> LoadPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, int max, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TechnicalPageRow>>(Pages.Take(max).ToList());

        public Task<int> CountExtractedPagesAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Pages.Count(p => p.ExtractionStatus == 1));

        public Task UpsertFindingAsync(Guid organizationId, Guid websiteId, Guid crawlJobId, string ruleCode, string ruleVersion, int category, int severity,
            string url, string? evidence, string description, string fingerprint, CancellationToken ct = default)
        {
            Upserts++;
            // MERGE semantics: unique per fingerprint; an existing finding keeps the version that first produced it.
            if (!Findings.ContainsKey(fingerprint)) Findings[fingerprint] = new StoredFinding(ruleCode, ruleVersion, url, evidence ?? string.Empty);
            return Task.CompletedTask;
        }

        public Task InsertEvaluationAsync(Guid organizationId, Guid websiteId, TechnicalEvaluationRow row, CancellationToken ct = default)
        {
            Evaluations.Add(row);
            return Task.CompletedTask;
        }

        public Task<TechnicalEvaluationRow?> GetLatestEvaluationAsync(Guid organizationId, Guid websiteId, Guid? crawlJobId, CancellationToken ct = default) =>
            Task.FromResult(Evaluations.Where(e => crawlJobId is null || e.CrawlJobId == crawlJobId).OrderByDescending(e => e.CompletedAt).FirstOrDefault());

        public Task<IReadOnlyList<TechnicalEvaluationRow>> ListLatestPerJobAsync(Guid organizationId, Guid websiteId, int take, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TechnicalEvaluationRow>>(Evaluations.GroupBy(e => e.CrawlJobId)
                .Select(g => g.OrderByDescending(e => e.CompletedAt).First()).Take(take).ToList());
    }
}
