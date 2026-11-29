using FluentAssertions;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Seo.Sitemap;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-008: pure tests of URL/metadata validation and of SM-001..SM-011 against crawl facts: shared URL normalization, redirects are not broken URLs,
/// a URL missing from the crawl is informational, missing crawl data is "Unavailable" (never zero matches), duplicates, robots, canonical and noindex handling,
/// and configurable severity.</summary>
public sealed class SitemapRuleEvaluatorTests
{
    private static readonly Uri Site = new("https://example.com");
    private static readonly IReadOnlyList<SitemapRuleDefinition> Defs = SitemapRuleCatalog.Defaults;

    private static bool InScope(Uri u) => UrlNormalizer.IsSameSite(Site, u, allowSubdomains: true);

    private static SitemapUrlEntry Entry(string loc, string? lastMod = null, string? freq = null, string? priority = null) =>
        SitemapRuleEvaluator.BuildEntry(new SitemapEntry(loc, lastMod, freq, priority), InScope);

    private static SitemapFileRecord SitemapFile(string url, params SitemapUrlEntry[] entries)
    {
        var f = new SitemapFileRecord { Url = url };
        f.Entries.AddRange(entries);
        return f;
    }

    private static SitemapCrawlPage Page(string path, int status = 200, string? finalUrl = null, string? canonical = null, string? robotsMeta = null, int? extraction = 1) => new()
    {
        CrawlPageId = Guid.NewGuid(), Url = "https://example.com" + path, FinalUrl = finalUrl, CrawlStatus = (int)CrawlPageStatus.Fetched, StatusCode = status,
        CanonicalUrl = canonical, RobotsMeta = robotsMeta, ExtractionStatus = extraction
    };

    private static SitemapEvaluation Evaluate(IReadOnlyList<SitemapFileRecord> files, IReadOnlyList<SitemapCrawlPage> pages, string? robots = null,
        IReadOnlyList<SitemapRuleDefinition>? defs = null) =>
        SitemapRuleEvaluator.Evaluate(new SitemapAuditContext(Site, "https://example.com/robots.txt", files, pages,
            robots is null ? RobotsPolicy.AllowAll : RobotsPolicy.Parse(robots, "SpocOrbitBot"), robotsAvailable: robots is not null,
            Array.Empty<SitemapChildProblem>(), InScope), defs ?? Defs);

    private static IEnumerable<string> Codes(SitemapEvaluation e) => e.Findings.Select(f => f.RuleCode).Distinct().OrderBy(c => c, StringComparer.Ordinal);

    [Fact]
    public void BuildEntry_NormalizesWithTheSharedNormalizer_AndFlagsInvalidFormatAndMetadata()
    {
        var ok = Entry("https://EXAMPLE.com:443/about/", "2026-01-05T10:00:00+00:00", "Weekly", "0.50");
        ok.Normalized.Should().Be("https://example.com/about");
        ok.FormatError.Should().BeNull();
        ok.ChangeFrequency.Should().Be("weekly");
        ok.Priority.Should().Be(0.5m);
        ok.MetadataProblems.Should().BeEmpty();

        Entry("not a url").FormatError.Should().NotBeNull();
        Entry("https://other.com/x").FormatError.Should().Contain("outside");
        Entry("https://blog.example.com/x").FormatError.Should().BeNull("sub-domains of the website are in scope");

        var bad = Entry("https://example.com/a", "yesterday", "sometimes", "1.5");
        bad.MetadataProblems.Should().HaveCount(3);
        bad.ChangeFrequency.Should().BeNull();
        bad.Priority.Should().BeNull();
    }

    [Fact]
    public void Evaluate_ComparesWithCrawlFacts_AndReportsEvidenceBackedFindings()
    {
        var entries = new[]
        {
            Entry("https://example.com/ok"),                          // matches the crawl, canonical matches
            Entry("https://EXAMPLE.com:443/Gone/"),                   // 404 in the crawl (host casing/port/slash must not matter... path case does)
            Entry("https://example.com/moved"),                       // redirects
            Entry("https://example.com/broken"),                      // 500
            Entry("https://example.com/canon"),                       // canonical points elsewhere
            Entry("https://example.com/hidden"),                      // noindex
            Entry("https://example.com/never-crawled"),               // not in the crawl
            Entry("https://example.com/private/page"),               // disallowed by robots
            Entry("https://example.com/ok"),                          // duplicate
            Entry("https://example.com/denied")                       // 403 is not "not found"
        };
        var pages = new[]
        {
            Page("/ok", canonical: "https://example.com/ok"), Page("/Gone", 404), Page("/moved", 200, finalUrl: "https://example.com/new"), Page("/broken", 503),
            Page("/canon", canonical: "https://example.com/other"), Page("/hidden", robotsMeta: "noindex, follow"), Page("/denied", 403), Page("/only-in-crawl")
        };

        var result = Evaluate(new[] { SitemapFile("https://example.com/sitemap.xml", entries) }, pages, robots: "User-agent: *\nDisallow: /private/");

        Codes(result).Should().Equal("SM-003", "SM-004", "SM-005", "SM-006", "SM-007", "SM-008", "SM-010");
        result.Findings.Single(f => f.RuleCode == "SM-004").Evidence.Should().Contain("404");
        result.Findings.Single(f => f.RuleCode == "SM-005").Evidence.Should().Contain("https://example.com/new");
        result.Findings.Single(f => f.RuleCode == "SM-003").Evidence.Should().Contain("https://example.com/other");
        result.Findings.Single(f => f.RuleCode == "SM-010").Url.Should().Be("https://example.com/ok");

        entries[0].ValidationStatus.Should().Be("Valid");
        entries[0].CanonicalMatch.Should().Be("Match");
        entries[1].ValidationStatus.Should().Be("Invalid");
        entries[2].ValidationStatus.Should().Be("Warning");
        entries[5].IsIndexable.Should().BeFalse();
        entries[5].ValidationStatus.Should().Be("Warning", "a noindex page listed in the sitemap is a warning");
        entries[6].ValidationStatus.Should().Be("Valid", "not being in the crawl is informational, not invalid");
        entries[8].IsDuplicate.Should().BeTrue();

        var c = result.Comparison;
        c.State.Should().Be("Available");
        (c.TotalSitemapUrls, c.MatchedWithCrawl, c.SitemapOnly, c.CrawlOnly, c.CanonicalConflicts, c.NoindexUrls).Should().Be((9, 7, 2, 1, 1, 1));
    }

    [Fact]
    public void Evaluate_WithoutCrawlData_IsUnavailable_NotZeroMatches_AndDoesNotReportMissingPages()
    {
        var e = Entry("https://example.com/a");

        var result = Evaluate(new[] { SitemapFile("https://example.com/sitemap.xml", e) }, Array.Empty<SitemapCrawlPage>());

        result.Comparison.State.Should().Be("Unavailable");
        result.Findings.Should().BeEmpty();
        e.IsFoundInCrawl.Should().BeNull();
        e.CanonicalMatch.Should().Be("Unavailable");
    }

    [Fact]
    public void Evaluate_ReportsInvalidXml_InvalidReferences_InvalidFormatAndMetadata_AndFileStatus()
    {
        var broken = new SitemapFileRecord { Url = "https://example.com/broken.xml", ParseError = "Unexpected end of file.", ErrorLine = 4, ErrorColumn = 9 };
        var index = new SitemapFileRecord { Url = "https://example.com/index.xml", Type = SitemapFileTypes.Index };
        index.ChildProblems.Add(new SitemapChildProblem("https://example.com/missing.xml", "The referenced sitemap could not be used: HTTP 404"));
        var urlset = SitemapFile("https://example.com/s.xml", Entry("ftp://example.com/x"), Entry("https://example.com/m", priority: "9"));

        var result = Evaluate(new[] { broken, index, urlset }, Array.Empty<SitemapCrawlPage>());

        Codes(result).Should().Equal("SM-001", "SM-002", "SM-009", "SM-011");
        result.Findings.Single(f => f.RuleCode == "SM-001").Evidence.Should().Contain("line 4").And.Contain("column 9");
        broken.ValidationStatus.Should().Be("Invalid");
        index.ValidationStatus.Should().Be("Warning");
        urlset.ValidationStatus.Should().Be("Warning");
    }

    [Fact]
    public void Catalog_DefinesSm001ToSm011_AndSeverityIsConfigurable()
    {
        SitemapRuleCatalog.Defaults.Select(d => d.RuleCode).Should().Equal(Enumerable.Range(1, 11).Select(i => $"SM-{i:000}"));
        SitemapRuleCatalog.Defaults.Should().OnlyContain(d => d.RuleVersion == SitemapRuleCatalog.Version && d.Recommendation.Length > 0);

        var tuned = SitemapRuleCatalog.Resolve(new Dictionary<string, string> { ["SM-007"] = "Error", ["SM-999"] = "Error", ["SM-001"] = "bogus" });
        tuned.Single(d => d.RuleCode == "SM-007").Severity.Should().Be(SeoSeverity.Error);
        tuned.Single(d => d.RuleCode == "SM-001").Severity.Should().Be(SeoSeverity.Error, "an unknown value keeps the default");

        var e = Entry("https://example.com/never");
        Evaluate(new[] { SitemapFile("https://example.com/s.xml", e) }, new[] { Page("/other") }, defs: tuned);
        e.ValidationStatus.Should().Be("Invalid");

        SitemapRuleCatalog.Fingerprint("SM-004", "https://example.com/a", "s.xml").Should()
            .Be(SitemapRuleCatalog.Fingerprint("SM-004", "https://example.com/a", "s.xml")).And.NotBe(SitemapRuleCatalog.Fingerprint("SM-005", "https://example.com/a", "s.xml"));
    }
}
