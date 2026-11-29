using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.AuditHistory;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.Sitemap;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Sitemap;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;
using static SpocOrbit.Platform.Tests.TestSupport.ScriptedSitemapFetcher;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-008: tenant/audit scoping, run guards and idempotent submission, discovery from robots.txt and common locations, nested indexes, crawl comparison,
/// SM findings with evidence, failure isolation, bounded retry, loop/size protection, rerun without duplicate rows or findings and the unavailable-crawl state
/// (in-memory fakes, no DB, no network).</summary>
public sealed class SitemapAuditServiceTests
{
    private const string Ns = "xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"";
    private const string Index = "https://example.com/sitemap-index.xml";
    private const string Pages = "https://example.com/sitemap-pages.xml";
    private const string Blog = "https://example.com/sitemap-blog.xml";

    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _job = Guid.NewGuid();
    private readonly FakeSitemapRepo _repo;
    private readonly FakeCrawlRunRepo _runs = new();
    private readonly ScriptedSitemapFetcher _fetcher = new();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakeAuditIssueRunStatusRepo _runStatuses = new();
    private readonly FakeIssueStatusService _issueStatus;

    public SitemapAuditServiceTests()
    {
        _repo = new FakeSitemapRepo(_org, _site);
        _issueStatus = new FakeIssueStatusService(_repo.ReviewStatuses, _repo.MirrorRuleStatus);
    }

    private static string UrlSet(params string[] locs) => $"<urlset {Ns}>" + string.Concat(locs.Select(l => $"<url><loc>{l}</loc></url>")) + "</urlset>";

    private static string IndexOf(params string[] locs) => $"<sitemapindex {Ns}>" + string.Concat(locs.Select(l => $"<sitemap><loc>{l}</loc></sitemap>")) + "</sitemapindex>";

    private static SitemapCrawlPage CrawlPage(string path, int status = 200) => new()
    {
        CrawlPageId = Guid.NewGuid(), Url = "https://example.com" + path, CrawlStatus = (int)CrawlPageStatus.Fetched, StatusCode = status
    };

    private SitemapAuditService Service(CrawlJobStatus status = CrawlJobStatus.Completed, SitemapAuditOptions? options = null)
    {
        options ??= new SitemapAuditOptions { RetryBackoffMilliseconds = 0, MinRequestIntervalMilliseconds = 0 };
        _runs.Jobs.Add(new CrawlJobRow { Id = _job, WebsiteId = _site, OrganizationId = _org, Status = (int)status });
        return new SitemapAuditService(_repo, _runs, new FakeWebsiteRepo(_org, _site), new FakeCrawlConfigRepo(), _fetcher, options, new CrawlerOptions(), new FixedClock(),
            NullLogger<SitemapAuditService>.Instance, _runStatuses, _issueStatus);
    }

    /// <summary>Serves the given responses by URL; everything else is a 404 (so absent common locations are normal).</summary>
    private void Serve(Dictionary<string, FetchedText> responses) =>
        _fetcher.Respond = (url, _) => responses.TryGetValue(url, out var r) ? r : new FetchedText(url, 404, null, null);

    private async Task ProcessAsync(SitemapAuditService service)
    {
        await service.RunAsync(_org, _site, _job);
        (await service.ProcessPendingAsync(TimeSpan.FromMinutes(10))).Should().Be(1);
    }

    /// <summary>robots.txt declares an index with a valid sitemap, a malformed one and an unusable reference; the crawl knows "/", "/about" and "/pricing".</summary>
    private void SeedNestedAudit()
    {
        _repo.Pages.AddRange(new[] { CrawlPage("/"), CrawlPage("/about"), CrawlPage("/pricing") });
        Serve(new Dictionary<string, FetchedText>
        {
            ["https://example.com/robots.txt"] = Text("https://example.com/robots.txt", $"User-agent: *\nDisallow: /private/\nSitemap: {Index}"),
            [Index] = Xml(Index, IndexOf(Pages, Blog, "not a url")),
            [Pages] = Xml(Pages, UrlSet("https://example.com/", "https://EXAMPLE.com:443/about/", "https://example.com/missing", "https://example.com/private/x", "https://other.com/x")),
            [Blog] = Xml(Blog, $"<urlset {Ns}><url><loc>https://example.com/a</loc></url>")
        });
    }

    [Fact]
    public async Task Reads_AndRun_OfAnotherOrganizationWebsiteOrAudit_AreNotFound()
    {
        var service = Service();

        await service.Invoking(s => s.GetSummaryAsync(Guid.NewGuid(), _site, _job)).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.GetSummaryAsync(_org, Guid.NewGuid(), _job)).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.GetComparisonAsync(_org, _site, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.RunAsync(Guid.NewGuid(), _site, _job)).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.GetSitemapAsync(_org, _site, _job, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.GetIssueAsync(_org, _site, _job, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Run_RequiresACompletedAudit_AndDuplicateSubmissionsShareOneRun()
    {
        await Service(CrawlJobStatus.Running).Invoking(s => s.RunAsync(_org, _site, _job)).Should().ThrowAsync<ConflictException>();

        _runs.Jobs.Clear();
        var service = Service();
        var first = await service.RunAsync(_org, _site, _job);
        var second = await service.RunAsync(_org, _site, _job);

        first.AlreadyInProgress.Should().BeFalse();
        second.AlreadyInProgress.Should().BeTrue();
        second.RunId.Should().Be(first.RunId);
        _repo.Runs.Should().ContainSingle();
    }

    [Fact]
    public async Task Process_DiscoversNestedSitemaps_NormalizesAndComparesWithTheCrawl_AndReportsEvidenceBackedIssues()
    {
        SeedNestedAudit();
        var service = Service();

        await ProcessAsync(service);

        // Files: index (robots.txt), valid sitemap and malformed sitemap (nested); absent common locations are not stored.
        _repo.Audits.Keys.Should().BeEquivalentTo(Index, Pages, Blog);
        _repo.Audits[Index].Save.Should().Match<SitemapAuditSave>(s => s.Type == "SitemapIndex" && s.DiscoverySource == "RobotsTxt" && s.ParentId == null);
        _repo.Audits[Pages].Save.Should().Match<SitemapAuditSave>(s => s.Type == "UrlSet" && s.DiscoverySource == "SitemapIndex" && s.ParentId == _repo.Audits[Index].Id);
        _repo.Audits[Blog].Save.ValidationStatus.Should().Be("Invalid");
        _fetcher.RequestsFor(Pages).Should().Be(1);

        _repo.Findings.Values.Select(f => f.RuleCode).Distinct().Should().BeEquivalentTo("SM-001", "SM-002", "SM-007", "SM-008", "SM-009");
        _repo.Findings.Values.Single(f => f.RuleCode == "SM-001").Evidence.Should().Contain("line 1").And.Contain(Blog);

        var summary = await service.GetSummaryAsync(_org, _site, _job);
        (summary.SitemapCount, summary.SitemapIndexCount, summary.TotalSitemapUrls).Should().Be((3, 1, 5));
        (summary.ValidUrls, summary.WarningUrls, summary.ErrorUrls).Should().Be((3, 2, 0));
        summary.MatchedCrawlCount.Should().Be(2);
        summary.SitemapOnlyCount.Should().Be(2);
        summary.CrawlOnlyCount.Should().Be(1);
        summary.ComparisonState.Should().Be("Available");
        summary.ProcessingStatus.Should().Be("Completed");

        var comparison = await service.GetComparisonAsync(_org, _site, _job);
        comparison.MatchedWithCrawl.Should().Be(2);
        comparison.SitemapOnly.Should().Be(2);
        comparison.CrawlOnly.Should().Be(1);

        var firstPage = await service.ListIssuesAsync(_org, _site, _job, new SitemapIssueFilter(null, null, null, null, false), 1, 2);
        firstPage.TotalCount.Should().Be(5);
        firstPage.Items.Select(i => i.RuleCode).Should().BeEquivalentTo("SM-001", "SM-009");
        (await service.ListIssuesAsync(_org, _site, _job, new SitemapIssueFilter(null, "Info", null, null, false), 1, 10)).Items.Should().ContainSingle(i => i.RuleCode == "SM-007");

        var detail = await service.GetIssueAsync(_org, _site, _job, firstPage.Items.First(i => i.RuleCode == "SM-001").Id);
        (detail.SitemapUrl, detail.TotalAffected).Should().Be((Blog, 1));
        detail.Evidence.Should().Contain("XML parse error");

        var pagesRow = await service.GetSitemapAsync(_org, _site, _job, _repo.Audits[Pages].Id);
        (pagesRow.ParentSitemapUrl, pagesRow.TotalUrls).Should().Be((Index, 5));
        var urls = await service.ListUrlsAsync(_org, _site, _job, _repo.Audits[Pages].Id, new SitemapUrlFilter(null, "Warning", null, null, null, null, false), 1, 10);
        urls.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task Process_OneFailingNestedSitemap_DoesNotStopTheOthers_AndFailuresAreRetriedBoundedTimes()
    {
        const string good = "https://example.com/good.xml";
        const string bad = "https://example.com/bad.xml";
        Serve(new Dictionary<string, FetchedText>
        {
            ["https://example.com/sitemap.xml"] = Xml("https://example.com/sitemap.xml", IndexOf(good, bad)),
            [good] = Xml(good, UrlSet("https://example.com/a")),
            [bad] = new FetchedText(bad, 500, null, null)
        });
        var service = Service();

        await ProcessAsync(service);

        _repo.Audits[good].Save.AuditStatus.Should().Be("Completed");
        _repo.Audits[bad].Save.Should().Match<SitemapAuditSave>(s => s.AuditStatus == "Failed" && s.ValidationStatus == "Failed" && s.ErrorMessage == "HTTP 500");
        _fetcher.RequestsFor(bad).Should().Be(1 + new SitemapAuditOptions().MaxRetries, "transient 5xx is retried a bounded number of times");
        _repo.Findings.Values.Should().Contain(f => f.RuleCode == "SM-009" && f.Evidence!.Contains("HTTP 500"));
        _repo.Runs.Single().Status.Should().Be("Completed");
    }

    [Fact]
    public async Task Process_TransientFailure_IsRetriedAndThenSucceeds()
    {
        const string url = "https://example.com/sitemap.xml";
        _fetcher.Respond = (u, attempt) => u != url ? new FetchedText(u, 404, null, null)
            : attempt == 0 ? new FetchedText(u, 503, null, null) : Xml(u, UrlSet("https://example.com/a"));
        var service = Service();

        await ProcessAsync(service);

        _fetcher.RequestsFor(url).Should().Be(2);
        _repo.Audits[url].Save.Should().Match<SitemapAuditSave>(s => s.AuditStatus == "Completed" && s.DiscoverySource == "CommonLocation" && s.TotalUrls == 1);
    }

    [Fact]
    public async Task Process_CircularIndexReferences_AreFetchedOnce_AndReportedAsInvalidReferences()
    {
        const string a = "https://example.com/a.xml";
        const string b = "https://example.com/b.xml";
        Serve(new Dictionary<string, FetchedText>
        {
            ["https://example.com/robots.txt"] = Text("https://example.com/robots.txt", $"Sitemap: {a}"),
            [a] = Xml(a, IndexOf(a, b)),
            [b] = Xml(b, IndexOf(a))
        });
        var service = Service();

        await ProcessAsync(service);

        _fetcher.RequestsFor(a).Should().Be(1);
        _fetcher.RequestsFor(b).Should().Be(1);
        _repo.Findings.Values.Count(f => f.RuleCode == "SM-009" && f.Evidence!.Contains("circular")).Should().Be(2);
    }

    [Fact]
    public async Task Process_NestingBeyondTheDepthLimit_IsNotFollowed()
    {
        const string deep = "https://example.com/deep.xml";
        Serve(new Dictionary<string, FetchedText>
        {
            ["https://example.com/sitemap.xml"] = Xml("https://example.com/sitemap.xml", IndexOf(deep)),
            [deep] = Xml(deep, UrlSet("https://example.com/a"))
        });
        var service = Service(options: new SitemapAuditOptions { MaxDepth = 0, RetryBackoffMilliseconds = 0, MinRequestIntervalMilliseconds = 0 });

        await ProcessAsync(service);

        _fetcher.RequestsFor(deep).Should().Be(0);
        _repo.Findings.Values.Should().Contain(f => f.RuleCode == "SM-009" && f.Evidence!.Contains("nesting limit"));
    }

    [Fact]
    public async Task Process_OversizedSitemap_IsRejectedWithoutParsing_AndRecordedAsFailed()
    {
        const string big = "https://example.com/big.xml";
        Serve(new Dictionary<string, FetchedText>
        {
            ["https://example.com/robots.txt"] = Text("https://example.com/robots.txt", $"Sitemap: {big}"),
            [big] = new FetchedText(big, 200, null, "Resource is too large.", FetchErrorKind.None, "application/xml")
        });
        var service = Service();

        await ProcessAsync(service);

        _repo.Audits[big].Save.Should().Match<SitemapAuditSave>(s => s.AuditStatus == "Failed" && s.ErrorCode == "FETCH_FAILED" && s.TotalUrls == 0);
        _repo.Audits[big].Save.ErrorMessage.Should().Contain("maximum size");
        _repo.Findings.Values.Should().Contain(f => f.RuleCode == "SM-009" && f.Url == big);
        _repo.Urls.Should().BeEmpty();
    }

    // ---- Design gap 7: source XML ----

    [Fact]
    public async Task Process_StoresEachDownloadedSitemap_EvenInvalidXml_AndTheSourceIsReadBackPerTenant()
    {
        SeedNestedAudit();
        var service = Service();
        await ProcessAsync(service);

        var pages = await service.GetSitemapSourceAsync(_org, _site, _job, _repo.Audits[Pages].Id);
        pages.Available.Should().BeTrue();
        pages.Content.Should().StartWith("<urlset").And.Contain("https://example.com/missing");
        pages.Truncated.Should().BeFalse();

        // The malformed sitemap is stored too, so the user can see why it failed to parse.
        (await service.GetSitemapSourceAsync(_org, _site, _job, _repo.Audits[Blog].Id)).Content.Should().NotEndWith("</urlset>");

        // Another organization's request never reads it.
        await service.Invoking(s => s.GetSitemapSourceAsync(Guid.NewGuid(), _site, _job, _repo.Audits[Pages].Id)).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Process_LongSitemap_IsStoredCutAtTheLimit_AndAFailedDownloadHasNoSource()
    {
        const string big = "https://example.com/big.xml";
        Serve(new Dictionary<string, FetchedText>
        {
            ["https://example.com/robots.txt"] = Text("https://example.com/robots.txt", $"Sitemap: {Pages}\nSitemap: {big}"),
            [Pages] = Xml(Pages, UrlSet("https://example.com/", "https://example.com/about")),
            [big] = new FetchedText(big, 200, null, "Resource is too large.", FetchErrorKind.None, "application/xml")
        });
        var service = Service(options: new SitemapAuditOptions { RetryBackoffMilliseconds = 0, MinRequestIntervalMilliseconds = 0, MaxStoredSourceChars = 40 });
        await ProcessAsync(service);

        var cut = await service.GetSitemapSourceAsync(_org, _site, _job, _repo.Audits[Pages].Id);
        cut.Content.Should().HaveLength(40);
        cut.Truncated.Should().BeTrue();

        var failed = await service.GetSitemapSourceAsync(_org, _site, _job, _repo.Audits[big].Id);
        failed.Available.Should().BeFalse();
        failed.Content.Should().BeNull();
        failed.UnavailableReason.Should().Contain("could not be downloaded");
    }

    [Fact]
    public async Task Process_Rerun_DoesNotDuplicateSitemapsUrlsOrFindings()
    {
        SeedNestedAudit();
        var service = Service();

        await ProcessAsync(service);
        var (files, urls, findings) = (_repo.Audits.Count, _repo.Urls.Count, _repo.Findings.Count);
        var calls = _repo.UpsertFindingCalls;
        await ProcessAsync(service);

        _repo.UpsertFindingCalls.Should().Be(2 * calls, "the second run evaluated the same findings again");
        (_repo.Audits.Count, _repo.Urls.Count, _repo.Findings.Count).Should().Be((files, urls, findings));
    }

    [Fact]
    public async Task Process_WithoutCrawlData_ReportsUnavailableComparison_NotZeroMatches_AndNoMissingPageIssues()
    {
        Serve(new Dictionary<string, FetchedText>
        {
            ["https://example.com/sitemap.xml"] = Xml("https://example.com/sitemap.xml", UrlSet("https://example.com/a", "https://example.com/b"))
        });
        var service = Service();

        await ProcessAsync(service);

        var comparison = await service.GetComparisonAsync(_org, _site, _job);
        comparison.State.Should().Be("Unavailable");
        comparison.MatchedWithCrawl.Should().BeNull();
        comparison.SitemapOnly.Should().BeNull();
        comparison.CrawlOnly.Should().BeNull();
        comparison.TotalSitemapUrls.Should().Be(2);
        _repo.Findings.Values.Should().NotContain(f => f.RuleCode == "SM-007");
        (await service.GetSummaryAsync(_org, _site, _job)).MatchedCrawlCount.Should().BeNull();
    }

    // ---- GAP-24: issue status ----

    [Fact]
    public async Task UpdateIssueStatus_SetsTheRuleStatus_ShowsItOnTheIssue_AndRejectsResolvedUnknownAndOtherTenant()
    {
        SeedNestedAudit();
        var service = Service();
        await ProcessAsync(service);
        var issue = (await service.ListIssuesAsync(_org, _site, _job, new SitemapIssueFilter(null, null, "SM-001", null, false), 1, 10)).Items.Single();
        issue.Status.Should().Be("Open");

        var result = await service.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Ignored");
        result.Status.Should().Be("Ignored");
        _issueStatus.Calls.Should().ContainSingle().Which.Should().Be((_org, _user, _site, IssueStatusTarget.ForRule("SM-001"), "Ignored"));
        (await service.GetIssueAsync(_org, _site, _job, issue.Id)).Issue.Status.Should().Be("Ignored");

        await service.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Open");
        (await service.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "IgnoredThisRun")).UpdatedFindings.Should().Be(0);
        _runStatuses.Rows.Should().ContainKey((_org, _site, _job, AuditIssueModules.Sitemaps, "SM-001"));
        (await service.GetIssueAsync(_org, _site, _job, issue.Id)).Issue.Status.Should().Be("IgnoredThisRun");

        await service.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, issue.Id, "Resolved")).Should().ThrowAsync<ValidationException>();
        await service.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, Guid.NewGuid(), "Open")).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.UpdateIssueStatusAsync(Guid.NewGuid(), _user, _site, _job, issue.Id, "Open")).Should().ThrowAsync<NotFoundException>();
    }

    // ---- GAP-06: CSV export ----

    [Fact]
    public async Task Export_Issues_NeedsACompletedRun_AndAppliesTheListFilters()
    {
        SeedNestedAudit();
        var service = Service();

        await service.Invoking(s => s.PrepareExportAsync(_org, _site, _job, SitemapExportScopes.Issues, null, NoIssueFilter, NoUrlFilter))
            .Should().ThrowAsync<ConflictException>();

        await ProcessAsync(service);
        var lines = await ExportAsync(service, SitemapExportScopes.Issues, null, new SitemapIssueFilter(null, "Info", null, null, false), NoUrlFilter);

        lines[0].Should().StartWith("Rule Code,Rule Name,Severity,Affected URLs");
        lines.Should().HaveCount(2, "header + the one Info rule");
        lines[1].Should().StartWith("SM-007,");
    }

    [Fact]
    public async Task Export_Urls_ExportsTheChosenFileWithTheListFilters_AndEscapesFormulaCells()
    {
        SeedNestedAudit();
        var service = Service();
        await ProcessAsync(service);
        var pagesId = _repo.Audits[Pages].Id;
        _repo.Urls[(pagesId, "formula")] = _repo.Urls.Values.First(u => u.ValidationStatus == "Warning") with { Url = "=cmd()", UrlHash = "formula" };

        var lines = await ExportAsync(service, SitemapExportScopes.Urls, pagesId, NoIssueFilter, new SitemapUrlFilter(null, "Warning", null, null, null, null, false));

        lines[0].Should().StartWith("URL,Normalized URL,Validation Status");
        lines.Should().HaveCount(4, "header + the file's two Warning URLs + the seeded one");
        lines.Skip(1).Should().OnlyContain(l => l.Contains(",Warning,"));
        lines.Should().Contain(l => l.StartsWith("'=cmd()"));
    }

    [Fact]
    public async Task Export_OtherTenantGets404_UrlsNeedASitemap_AndUnsupportedScopeIsRejected()
    {
        var service = Service();

        await service.Invoking(s => s.PrepareExportAsync(Guid.NewGuid(), _site, _job, SitemapExportScopes.Issues, null, NoIssueFilter, NoUrlFilter))
            .Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.PrepareExportAsync(_org, _site, _job, SitemapExportScopes.Urls, null, NoIssueFilter, NoUrlFilter))
            .Should().ThrowAsync<ValidationException>();
        await service.Invoking(s => s.PrepareExportAsync(_org, _site, _job, "sitemaps", null, NoIssueFilter, NoUrlFilter))
            .Should().ThrowAsync<ValidationException>();
    }

    private static readonly SitemapIssueFilter NoIssueFilter = new(null, null, null, null, false);
    private static readonly SitemapUrlFilter NoUrlFilter = new(null, null, null, null, null, null, false);

    private async Task<string[]> ExportAsync(SitemapAuditService service, string scope, Guid? sitemapId, SitemapIssueFilter issues, SitemapUrlFilter urls)
    {
        var export = await service.PrepareExportAsync(_org, _site, _job, scope, sitemapId, issues, urls);
        using var ms = new MemoryStream();
        await export.WriteAsync(ms, CancellationToken.None);
        return Encoding.UTF8.GetString(ms.ToArray()).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
    }
}
