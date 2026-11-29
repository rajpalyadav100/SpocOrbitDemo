using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Models.LinksImages;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Application.Services;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Domain.Exceptions;
using SpocOrbit.Platform.Tests.TestSupport;
using Xunit;
using static SpocOrbit.Platform.Tests.TestSupport.ScriptedLinkFetcher;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-007: tenant/audit scoping, run guards and idempotent submission, extraction + classification + single validation per URL, evidence-backed
/// issues, rerun without duplicate rows or findings, transient failures never reported as broken, status update and the issues CSV (in-memory fakes).</summary>
public sealed class LinksImagesServiceTests
{
    private const string Home = "https://example.com/";

    private readonly Guid _org = Guid.NewGuid();
    private readonly Guid _site = Guid.NewGuid();
    private readonly Guid _job = Guid.NewGuid();
    private readonly Guid _user = Guid.NewGuid();
    private readonly FakeLinksImagesRepo _repo;
    private readonly FakeCrawlRunRepo _runs = new();
    private readonly FakeAuditIssueRunStatusRepo _runStatuses = new();
    private readonly ScriptedLinkFetcher _fetcher = new();
    private readonly LinkPage _home = Page("/", "Homepage");
    private readonly LinkPage _about = Page("/about");
    private readonly LinkPage _pricing = Page("/pricing", "Sitemap");

    public LinksImagesServiceTests()
    {
        _repo = new FakeLinksImagesRepo(_org, _site, _job);
        _fetcher.Respond = (url, _) => url switch
        {
            "https://example.com/gone" => Ok(url, 404),
            "https://example.com/img/a.png" => Ok(url, 200, "image/png", 1_000),
            "https://example.com/img/b.png" => Ok(url, 200, "image/png", 900_000),
            _ => Ok(url, 200)
        };
    }

    private static LinkPage Page(string path, string source = "InternalLink") => new()
    {
        CrawlPageId = Guid.NewGuid(), Url = "https://example.com" + path, CrawlStatus = (int)CrawlPageStatus.Fetched, StatusCode = 200, DiscoverySource = source,
        ExtractionStatus = 1, FetchedAt = Fetched
    };

    private static readonly DateTimeOffset Fetched = new(2026, 11, 12, 9, 30, 0, TimeSpan.Zero);

    private LinksImagesService Service(CrawlJobStatus status = CrawlJobStatus.Completed, LinksImagesOptions? options = null)
    {
        options ??= new LinksImagesOptions { RetryBackoffMilliseconds = 0, RequestsPerHostSecond = 0 };
        _runs.Jobs.Add(new CrawlJobRow { Id = _job, WebsiteId = _site, OrganizationId = _org, Status = (int)status });
        var rules = new ILinkImageRule[]
        {
            new BrokenInternalLinkRule(), new RedirectingInternalLinkRule(), new OrphanPageCandidateRule(), new LowInternalLinksRule(), new ExcessiveRedirectChainRule(),
            new NonCanonicalInternalLinkRule(), new MissingAltAttributeRule(), new LargeImagePayloadRule(), new NonOptimalDimensionsRule(), new MissingWidthHeightRule()
        };
        return new LinksImagesService(_repo, _runs, new FakeWebsiteRepo(_org, _site), new FakeCrawlConfigRepo(),
            new LinkImageRuleEngine(rules, NullLogger<LinkImageRuleEngine>.Instance), new LinkImageValidator(_fetcher, options, NullLogger<LinkImageValidator>.Instance),
            options, new FixedClock(), NullLogger<LinksImagesService>.Instance, _runStatuses,
            new FakeIssueStatusService(_repo.ReviewStatuses, (rule, status) => _repo.SetRuleStatusAsync(_org, _site, rule, status).Result));
    }

    /// <summary>Home links to /about (crawled), /gone (not crawled, 404), an external site and a look-alike host, and has a decorative and an alt-less image.
    /// /about links back to home. /pricing is linked from nowhere.</summary>
    private void SeedAudit()
    {
        _repo.Pages.AddRange(new[] { _home, _about, _pricing });
        _repo.Facts.Add(new LinksImagesFactsRow
        {
            CrawlPageId = _home.CrawlPageId, Url = _home.Url,
            LinksJson = "[{\"url\":\"https://example.com/about\",\"text\":\"About\"},{\"url\":\"https://example.com/gone\",\"text\":\"Old\"},"
                        + "{\"url\":\"https://other.com/x\",\"text\":\"Other\"},{\"url\":\"https://example.com.evil.com/\",\"text\":\"Evil\"}]",
            ImagesJson = "[{\"url\":\"https://example.com/img/a.png\",\"alt\":\"\",\"altMissing\":false,\"width\":10,\"height\":10},"
                         + "{\"url\":\"https://example.com/img/b.png\",\"alt\":null,\"altMissing\":true,\"width\":null,\"height\":null}]"
        });
        _repo.Facts.Add(new LinksImagesFactsRow { CrawlPageId = _about.CrawlPageId, Url = _about.Url, LinksJson = "[{\"url\":\"" + Home + "\",\"text\":\"Home\"}]", ImagesJson = "[]" });
        _repo.Facts.Add(new LinksImagesFactsRow { CrawlPageId = _pricing.CrawlPageId, Url = _pricing.Url, LinksJson = "[]", ImagesJson = "[]" });
    }

    private async Task<LinksImagesService> AnalyzedAsync(LinksImagesOptions? options = null)
    {
        SeedAudit();
        var service = Service(options: options);
        await service.RunAsync(_org, _site, _job);
        (await service.ProcessPendingAsync(TimeSpan.FromMinutes(10))).Should().Be(1);
        return service;
    }

    private static readonly LinksImagesIssueFilter AllIssues = new(null, null, null, null, null, null);

    [Fact]
    public async Task Reads_OfAnotherOrganizationOrWebsiteOrAudit_AreNotFound()
    {
        var service = Service();
        await service.Invoking(s => s.GetSummaryAsync(Guid.NewGuid(), _site, _job)).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.GetSummaryAsync(_org, Guid.NewGuid(), _job)).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.GetSummaryAsync(_org, _site, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await service.Invoking(s => s.UpdateIssueStatusAsync(Guid.NewGuid(), _user, _site, _job, Guid.NewGuid(), "Open")).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Run_RequiresACompletedAuditWithFacts_AndDuplicateSubmissionsShareOneRun()
    {
        await Service(CrawlJobStatus.Running).Invoking(s => s.RunAsync(_org, _site, _job)).Should().ThrowAsync<ConflictException>();

        _runs.Jobs.Clear();
        var service = Service();
        await service.Invoking(s => s.RunAsync(_org, _site, _job)).Should().ThrowAsync<ConflictException>("the audit has no extracted page facts");

        SeedAudit();
        var first = await service.RunAsync(_org, _site, _job);
        var second = await service.RunAsync(_org, _site, _job);
        first.AlreadyInProgress.Should().BeFalse();
        second.AlreadyInProgress.Should().BeTrue();
        second.RunId.Should().Be(first.RunId);
        _repo.Runs.Should().ContainSingle();
    }

    [Fact]
    public async Task Process_ClassifiesLinks_ValidatesEachTargetOnce_AndReportsEvidenceBackedIssues()
    {
        var service = await AnalyzedAsync();

        // Internal vs external: the look-alike host is external; only uncrawled internal targets and images are requested (never external links).
        _repo.Links.Count(l => l.LinkType == LinkTypes.Internal).Should().Be(3);
        _repo.Links.Count(l => l.LinkType == LinkTypes.External).Should().Be(2);
        _fetcher.Requests.Should().BeEquivalentTo("https://example.com/gone", "https://example.com/img/a.png", "https://example.com/img/b.png");

        var summary = await service.GetSummaryAsync(_org, _site, _job);
        summary.Status.Should().Be("Completed");
        summary.TotalInternalLinks.Should().Be(3);
        summary.OutgoingLinks.Should().Be(2);
        summary.BrokenInternalLinks.Should().Be(1);
        summary.OrphanPageCandidates.Should().Be(1);
        summary.ImagesAnalyzed.Should().Be(2);
        summary.Coverage.PagesDiscovered.Should().Be(3);

        var issues = (await service.ListIssuesAsync(_org, _site, _job, AllIssues, 1, 50)).Items;
        summary.TabCounts.LinkIssues.Should().Be(issues.Where(i => i.Type == "Link").Sum(i => i.Occurrences), "dashboard totals match the issue listing");
        summary.ImageIssues.Should().Be(issues.Where(i => i.Type == "Image").Sum(i => i.Occurrences));

        var broken = await service.GetIssueAsync(_org, _site, _job, issues.Single(i => i.RuleCode == "LINK-001").Id);
        var hit = broken.AffectedPages.Single();
        hit.Url.Should().Be(_home.Url);
        hit.TargetUrl.Should().Be("https://example.com/gone");
        hit.HttpStatus.Should().Be(404);
        // Design gap 5: the link's anchor text and when the referring page was fetched.
        hit.AnchorText.Should().Be("Old");
        hit.LastCrawledAt.Should().Be(Fetched);
        broken.RuleVersion.Should().Be(LinkImageRuleCatalog.Version);

        var orphan = await service.GetIssueAsync(_org, _site, _job, issues.Single(i => i.RuleCode == "LINK-003").Id);
        orphan.AffectedPages.Single().Url.Should().Be(_pricing.Url);
        orphan.AffectedPages.Single().Evidence.Should().Contain("candidate").And.Contain("Crawl coverage");

        // The decorative image (empty alt) is not an error; the image without alt is, and carries the image URL and the referring page.
        var alt = await service.GetIssueAsync(_org, _site, _job, issues.Single(i => i.RuleCode == "IMG-001").Id);
        alt.AffectedPages.Should().ContainSingle().Which.ImageUrl.Should().Be("https://example.com/img/b.png");
        alt.AffectedPages.Single().Url.Should().Be(_home.Url);
        alt.AffectedPages.Single().AltText.Should().BeNull("the image has no alt attribute");
        alt.AffectedPages.Single().AnchorText.Should().BeNull("an image occurrence has no link");
        issues.Single(i => i.RuleCode == "IMG-002").Occurrences.Should().Be(1);
    }

    [Fact]
    public async Task GetSummary_ChangeFigures_ComparedWithThePreviousAnalyzedAudit()
    {
        // GAP-11: the % change per KPI is computed by the backend (no previous audit -> no change figures).
        var service = await AnalyzedAsync();
        (await service.GetSummaryAsync(_org, _site, _job)).Changes.Should().BeNull();

        // An earlier audit: 2 internal / 4 outgoing links, 3 orphans, 2 images and no rule findings (zero baselines are omitted).
        var current = _repo.Runs.Single();
        var previousStats = new LinksImagesStats(2, 4, 3, 0, 0, 3, 2, 2, 0, 0, 0, 3, 3, 3, 100);
        _repo.Runs.Add(new LinksImagesRunRow
        {
            Id = Guid.NewGuid(), CrawlJobId = Guid.NewGuid(), RuleSetVersion = current.RuleSetVersion, Status = "Completed", CompletedAt = current.CompletedAt!.Value.AddDays(-1),
            ResultsJson = JsonSerializer.Serialize(new LinksImagesResults(previousStats, Array.Empty<LinksImagesRuleResult>(), Array.Empty<string>()),
                new JsonSerializerOptions(JsonSerializerDefaults.Web))
        });

        var changes = (await service.GetSummaryAsync(_org, _site, _job)).Changes;
        changes.Should().BeEquivalentTo(new Dictionary<string, double>
        {
            ["totalInternalLinks"] = 50,     // 2 -> 3
            ["outgoingLinks"] = -50,         // 4 -> 2
            ["orphanPageCandidates"] = -66.7, // 3 -> 1
            ["imagesAnalyzed"] = 0           // 2 -> 2
        });
    }

    [Fact]
    public async Task Process_Rerun_DoesNotDuplicateOccurrencesFindingsOrRequests()
    {
        var service = await AnalyzedAsync();
        var links = _repo.Links.Count;
        var images = _repo.Images.Count;
        var findings = _repo.Findings.Count;
        var requests = _fetcher.Requests.Count;

        await service.RunAsync(_org, _site, _job);
        (await service.ProcessPendingAsync(TimeSpan.FromMinutes(10))).Should().Be(1);

        _repo.Links.Count.Should().Be(links);
        _repo.Images.Count.Should().Be(images);
        _repo.Findings.Count.Should().Be(findings, "fingerprints are stable, so findings are updated, never duplicated");
        _fetcher.Requests.Count.Should().Be(requests, "already validated URLs are not fetched again");
    }

    [Fact]
    public async Task Process_TransientFailure_IsNotReportedAsABrokenLink()
    {
        _fetcher.Respond = (url, _) => url == "https://example.com/gone" ? Failure(url, FetchErrorKind.Timeout) : Ok(url, 200, "image/png", 1);
        var service = await AnalyzedAsync();

        _repo.Links.Single(l => l.TargetUrl.EndsWith("/gone")).CheckStatus.Should().Be(LinkCheckStatuses.Failed);
        var issues = (await service.ListIssuesAsync(_org, _site, _job, AllIssues, 1, 50)).Items;
        issues.Single(i => i.RuleCode == "LINK-001").Occurrences.Should().Be(0);
        (await service.GetSummaryAsync(_org, _site, _job)).KeyInsights.Select(i => i.Text).Should().Contain(t => t.Contains("could not be validated"));
    }

    [Fact]
    public async Task UpdateStatus_AcceptsTheUnifiedStatuses_ButRejectsResolved()
    {
        var service = await AnalyzedAsync();
        var broken = (await service.ListIssuesAsync(_org, _site, _job, AllIssues, 1, 50)).Items.Single(i => i.RuleCode == "LINK-001");

        var ignored = await service.UpdateIssueStatusAsync(_org, _user, _site, _job, broken.Id, "Ignored");
        ignored.Status.Should().Be("Ignored");
        ignored.FindingsUpdated.Should().Be(1);
        (await service.ListIssuesAsync(_org, _site, _job, AllIssues with { Status = "Ignored" }, 1, 50)).Items.Should().ContainSingle(i => i.RuleCode == "LINK-001");

        // GAP-18: InReview is a unified status now; Resolved only follows a passed verification.
        (await service.UpdateIssueStatusAsync(_org, _user, _site, _job, broken.Id, "InReview")).Status.Should().Be("InReview");
        (await service.ListIssuesAsync(_org, _site, _job, AllIssues with { Status = "InReview" }, 1, 50)).Items.Should().ContainSingle(i => i.RuleCode == "LINK-001");
        await service.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, broken.Id, "Resolved")).Should().ThrowAsync<ValidationException>();
        await service.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, Guid.NewGuid(), "Open")).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task UpdateStatus_FixedIsUnified_IgnoredThisRunStaysPerAudit_AndNeitherResolvesFindings()
    {
        var service = await AnalyzedAsync();
        var broken = (await service.ListIssuesAsync(_org, _site, _job, AllIssues, 1, 50)).Items.Single(i => i.RuleCode == "LINK-001");
        // A status stored for another audit of the website does not apply to this one.
        _runStatuses.Rows[(_org, _site, Guid.NewGuid(), "LinksImages", "LINK-001")] = "IgnoredThisRun";

        // GAP-18: Fixed is the unified (website-wide) status; the finding stays open, it is not a verified Resolved.
        var marked = await service.UpdateIssueStatusAsync(_org, _user, _site, _job, broken.Id, "fixed");
        marked.Status.Should().Be("Fixed");
        _repo.Findings.Values.Where(f => f.RuleCode == "LINK-001").Should().OnlyContain(f => f.Status == 0, "Fixed is an unverified claim, not a verified Resolved");
        (await service.GetIssueAsync(_org, _site, _job, broken.Id)).Issue.Status.Should().Be("Fixed");

        (await service.UpdateIssueStatusAsync(_org, _user, _site, _job, broken.Id, "IgnoredThisRun")).Status.Should().Be("IgnoredThisRun");
        (await service.ListIssuesAsync(_org, _site, _job, AllIssues with { Status = "IgnoredThisRun" }, 1, 50)).Items.Should().ContainSingle(i => i.RuleCode == "LINK-001");

        (await service.UpdateIssueStatusAsync(_org, _user, _site, _job, broken.Id, "Open")).Status.Should().Be("Open");
        _runStatuses.Rows.Keys.Should().NotContain(k => k.Audit == _job);
        (await service.GetIssueAsync(_org, _site, _job, broken.Id)).Issue.Status.Should().Be("Open");

        await service.UpdateIssueStatusAsync(_org, _user, _site, _job, broken.Id, "Ignored");
        await service.Invoking(s => s.UpdateIssueStatusAsync(_org, _user, _site, _job, broken.Id, "IgnoredThisRun")).Should().ThrowAsync<ConflictException>("the rule is ignored for the website");
    }

    [Fact]
    public async Task Export_Issues_StreamsCsvWithFilters_AndRejectsUnknownScope()
    {
        var service = await AnalyzedAsync();

        var export = await service.PrepareExportAsync(_org, _site, _job, "issues", AllIssues with { Type = "Image" }, new LinksImagesLinkFilter(null, null, null, null),
            new LinksImagesImageFilter(null, null, null, null, null, null, null));
        using var stream = new MemoryStream();
        await export.WriteAsync(stream, CancellationToken.None);
        var csv = Encoding.UTF8.GetString(stream.ToArray());

        csv.Should().StartWith("Rule Code,Rule Name,Type").And.Contain("IMG-001").And.NotContain("LINK-001");
        await service.Invoking(s => s.PrepareExportAsync(_org, _site, _job, "bogus", AllIssues, new LinksImagesLinkFilter(null, null, null, null),
            new LinksImagesImageFilter(null, null, null, null, null, null, null))).Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Process_ImageLargerThanItsDisplayedSize_IsSavedWithNaturalDimensions_AndReportedAsIMG003()
    {
        // GAP-29: a.png is displayed at 10x10 (width/height attributes) and its header says 400x400.
        var respond = _fetcher.Respond;
        _fetcher.Respond = (url, n) => url == "https://example.com/img/a.png"
            ? Ok(url, 200, "image/png", 1_000) with { BodyPrefix = ImageDimensionReaderTests.Png(400, 400) }
            : respond(url, n);

        var service = await AnalyzedAsync();

        var image = _repo.Images.Single(i => i.ImageUrl == "https://example.com/img/a.png");
        (image.NaturalWidth, image.NaturalHeight).Should().Be((400, 400));
        var issues = (await service.ListIssuesAsync(_org, _site, _job, AllIssues, 1, 50)).Items;
        var detail = await service.GetIssueAsync(_org, _site, _job, issues.Single(i => i.RuleCode == "IMG-003").Id);
        detail.AffectedPages.Should().ContainSingle().Which.ImageUrl.Should().Be("https://example.com/img/a.png");
    }

    [Fact]
    public async Task Process_ImageHeaderBudgetUsedUp_RemainingImagesAreValidatedFromHeadersOnly()
    {
        // GAP-29: a 1-byte budget is used up by the first image (one check at a time), so the second one asks for no header bytes.
        var respond = _fetcher.Respond;
        _fetcher.Respond = (url, n) => url.Contains("/img/") ? respond(url, n) with { BodyPrefix = ImageDimensionReaderTests.Png(400, 400) } : respond(url, n);

        await AnalyzedAsync(new LinksImagesOptions { RetryBackoffMilliseconds = 0, RequestsPerHostSecond = 0, MaxConcurrency = 1, MaxImageHeaderBytesPerRun = 1 });

        var imageLimits = _fetcher.Requests.Zip(_fetcher.Limits).Where(r => r.First.Contains("/img/")).Select(r => r.Second.ImagePrefixBytes);
        imageLimits.Should().Equal(65_536, 0);
        _repo.Images.Single(i => i.ImageUrl == "https://example.com/img/b.png").NaturalWidth.Should().BeNull();
    }
}
