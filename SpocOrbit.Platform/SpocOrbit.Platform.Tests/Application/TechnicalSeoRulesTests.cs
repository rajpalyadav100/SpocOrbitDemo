using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Seo.Technical;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-004: TECH-001..TECH-010 (GAP-08: TECH-011..TECH-013), the indexability classifier (robots.txt vs noindex) and the engine's isolation/versioning contract.</summary>
public sealed class TechnicalSeoRulesTests
{
    private const string Self = "<self>";

    private static TechnicalPage Page(string path, string? title = "Title", string? meta = "Meta", string? canonical = Self, string? robots = null,
        string? xRobots = null, IEnumerable<TechnicalHeading>? headings = null, IEnumerable<TechnicalImage>? images = null,
        IEnumerable<TechnicalLink>? links = null, int? status = 200, string[]? chain = null, string? final = null, int crawlStatus = 1,
        string? skipped = null, bool facts = true, IEnumerable<TechnicalHreflang>? hreflang = null, string[]? insecure = null,
        string origin = "https://example.com", string? discovery = null)
    {
        var url = origin + path;
        return new TechnicalPage
        {
            CrawlPageId = Guid.NewGuid(), Url = url, FinalUrl = final, CrawlStatus = crawlStatus, StatusCode = status, SkippedReason = skipped,
            RedirectChain = chain ?? Array.Empty<string>(), HasFacts = facts, ExtractionStatus = facts ? "Completed" : "None",
            Title = title, MetaDescription = meta, CanonicalUrl = canonical == Self ? url : canonical, RobotsMeta = robots, XRobotsTag = xRobots,
            Headings = (headings ?? new[] { new TechnicalHeading(1, "H") }).ToList(),
            Images = (images ?? Array.Empty<TechnicalImage>()).ToList(), Links = (links ?? Array.Empty<TechnicalLink>()).ToList(),
            Hreflang = (hreflang ?? Array.Empty<TechnicalHreflang>()).ToList(), InsecureResources = insecure, DiscoverySource = discovery
        };
    }

    private static TechnicalHreflang H(string code, string pathOrUrl) =>
        new(code, pathOrUrl.StartsWith("http", StringComparison.Ordinal) ? pathOrUrl : "https://example.com" + pathOrUrl);

    private static List<string> Urls(ITechnicalRule rule, TechnicalRuleConfig? config = null, params TechnicalPage[] pages) =>
        rule.Evaluate(new TechnicalAuditContext(pages), config ?? new TechnicalRuleConfig(null)).Select(f => f.Url).ToList();

    [Fact]
    public void MissingTitle_FlagsOnlyExtractedNonRedirectedPagesWithoutATitle()
    {
        var redirected = Page("/old", title: null, chain: new[] { "https://example.com/new" }, final: "https://example.com/new");

        Urls(new MissingTitleTechRule(), null, Page("/a", title: null), Page("/b"), redirected, Page("/c", title: null, facts: false))
            .Should().Equal("https://example.com/a");
    }

    [Fact]
    public void DuplicateTitles_FlagsEveryPageSharingATitleIgnoringCaseAndWhitespace()
    {
        Urls(new DuplicateTitleTechRule(), null, Page("/a", title: "Pricing  Plans"), Page("/b", title: "pricing plans"), Page("/c", title: "Unique"))
            .Should().BeEquivalentTo("https://example.com/a", "https://example.com/b");
    }

    [Fact]
    public void MissingMetaDescription_FlagsPagesWithoutOne() =>
        Urls(new MissingMetaDescriptionTechRule(), null, Page("/a", meta: ""), Page("/b")).Should().Equal("https://example.com/a");

    [Fact]
    public void Noindex_DetectsMetaAndHeaderDirectives_NeverRobotsTxt()
    {
        var blocked = Page("/blocked", facts: false, status: null, crawlStatus: 3, skipped: "Blocked by robots.txt.");

        Urls(new NoindexTechRule(), null, Page("/meta", robots: "noindex, follow"), Page("/header", xRobots: "googlebot: noindex"),
                Page("/ok", robots: "index,follow"), blocked)
            .Should().BeEquivalentTo("https://example.com/meta", "https://example.com/header");
    }

    [Fact]
    public void Canonical_FlagsMissingInvalidDifferentAndFailingTarget_ButNotSelfReferencing()
    {
        var broken = Page("/gone", status: 404);
        var pages = new[]
        {
            Page("/self"), Page("/missing", canonical: null), Page("/invalid", canonical: "ftp://x"),
            Page("/other", canonical: "https://example.com/self"), Page("/tofail", canonical: "https://example.com/gone"), broken
        };

        Urls(new CanonicalTechRule(), null, pages).Should()
            .BeEquivalentTo("https://example.com/missing", "https://example.com/invalid", "https://example.com/other", "https://example.com/tofail");
    }

    [Fact]
    public void RedirectChain_UsesConfiguredMaxHops_AndDetectsLoops()
    {
        var one = Page("/one", chain: new[] { "https://example.com/x" }, final: "https://example.com/x");
        var two = Page("/two", chain: new[] { "https://example.com/y", "https://example.com/z" }, final: "https://example.com/z");
        var loop = Page("/loop", chain: new[] { "https://example.com/l2", "https://example.com/loop" }, final: null);
        var rule = new RedirectChainTechRule();

        Urls(rule, null, one, two, loop).Should().BeEquivalentTo("https://example.com/two", "https://example.com/loop");
        Urls(rule, new TechnicalRuleConfig(JsonDocument.Parse("{\"maxHops\":2}").RootElement), one, two).Should().BeEmpty();
    }

    [Fact]
    public void BrokenInternalLinks_FlagsCrawledTargetsReturning4xx_NotUncrawledOrRobotsBlockedOnes()
    {
        var source = Page("/src", links: new[]
        {
            new TechnicalLink("https://example.com/404", true), new TechnicalLink("https://example.com/never-crawled", true),
            new TechnicalLink("https://example.com/blocked", true), new TechnicalLink("https://other.com/404", false)
        });
        var dead = Page("/404", status: 404, crawlStatus: 2, facts: false);
        var blocked = Page("/blocked", status: null, crawlStatus: 3, facts: false, skipped: "Blocked by robots.txt.");

        var found = new BrokenInternalLinksTechRule().Evaluate(new TechnicalAuditContext(new[] { source, dead, blocked }), new TechnicalRuleConfig(null)).ToList();

        found.Should().ContainSingle().Which.Evidence.Should().StartWith("1 internal link(s)").And.Contain("/404 (404)");
    }

    [Fact]
    public void ClickDepth_FlagsPagesBeyondMaxDepthFromTheHomePage_RedirectsAreNotClicks()
    {
        // GAP-35: home -> /a -> /b -> /old (redirects to /c, no extra click) -> /d. Depths: a=1, b=2, c=3, d=4. /c and /d are also in
        // the sitemap, so their stored crawl depth would be 0; the rule must use the link graph instead.
        static TechnicalLink L(string path) => new("https://example.com" + path, true);
        var pages = new[]
        {
            Page("/", links: new[] { L("/a") }, discovery: "Homepage"),
            Page("/a", links: new[] { L("/b") }, discovery: "InternalLink"),
            Page("/b", links: new[] { L("/old") }, discovery: "InternalLink"),
            Page("/old", chain: new[] { "https://example.com/c" }, final: "https://example.com/c", facts: false, discovery: "InternalLink"),
            Page("/c", links: new[] { L("/d") }, discovery: "Sitemap"),
            Page("/d", discovery: "Sitemap")
        };
        var rule = new ClickDepthTechRule();

        var found = rule.Evaluate(new TechnicalAuditContext(pages), new TechnicalRuleConfig(null)).ToList();

        found.Should().ContainSingle().Which.Should().Be(new TechnicalFinding("https://example.com/d",
            "4 clicks from the home page in this crawl (maxDepth 3), e.g. via https://example.com/c"));
        Urls(rule, new TechnicalRuleConfig(JsonDocument.Parse("{\"maxDepth\":4}").RootElement), pages).Should().BeEmpty();
    }

    [Fact]
    public void ClickDepth_WithoutAHomepageRow_ReportsNothing() =>
        Urls(new ClickDepthTechRule(), null,
            Page("/a", links: new[] { new TechnicalLink("https://example.com/b", true) }), Page("/b"))
        .Should().BeEmpty();

    [Fact]
    public void H1Rules_SplitMissingFromMultiple()
    {
        var none = Page("/none", headings: new[] { new TechnicalHeading(2, "x") });
        var two = Page("/two", headings: new[] { new TechnicalHeading(1, "a"), new TechnicalHeading(1, "b") });
        var one = Page("/one");

        Urls(new MissingH1TechRule(), null, none, two, one).Should().Equal("https://example.com/none");
        Urls(new MultipleH1TechRule(), null, none, two, one).Should().Equal("https://example.com/two");
    }

    [Fact]
    public void ImagesMissingAlt_CountsOnlyAbsentAlt_NotEmptyAlt()
    {
        var page = Page("/a", images: new[] { new TechnicalImage("1", true), new TechnicalImage("2", false), new TechnicalImage("3", true) });

        new ImagesMissingAltTechRule().Evaluate(new TechnicalAuditContext(new[] { page, Page("/b") }), new TechnicalRuleConfig(null)).Should()
            .ContainSingle().Which.Evidence.Should().Be("2 of 3 images are missing alt text");
    }

    [Fact]
    public void Indexability_KeepsRobotsTxtSeparateFromNoindex_AndScoreIsTheIndexableShare()
    {
        var pages = new[]
        {
            Page("/ok"), Page("/noindex", robots: "noindex"), Page("/nofollow", robots: "nofollow"),
            Page("/blocked", facts: false, status: null, crawlStatus: 3, skipped: "Blocked by robots.txt."),
            Page("/moved", chain: new[] { "https://example.com/ok" }, final: "https://example.com/ok"),
            Page("/conflict", canonical: "https://example.com/ok"), Page("/err", facts: false, status: 500, crawlStatus: 2)
        };
        var audit = new TechnicalAuditContext(pages);

        TechnicalAnalysis.Classify(pages[3], audit).Key.Should().Be(TechnicalAnalysis.RobotsBlocked).And.NotBe(TechnicalAnalysis.Noindex);
        var breakdown = TechnicalAnalysis.Breakdown(audit);
        breakdown.ToDictionary(b => b.Type, b => b.Pages).Should().Equal(new Dictionary<string, int>
        {
            [TechnicalAnalysis.Indexable] = 1, [TechnicalAnalysis.Noindex] = 1, [TechnicalAnalysis.Nofollow] = 1, [TechnicalAnalysis.RobotsBlocked] = 1,
            [TechnicalAnalysis.CanonicalConflict] = 1, [TechnicalAnalysis.Redirected] = 1, [TechnicalAnalysis.Other] = 1
        });
        breakdown.Sum(b => b.Pages).Should().Be(pages.Length);
        TechnicalAnalysis.Score(breakdown, pages.Length).Should().Be(14); // 1 of 7 pages
    }

    [Fact]
    public void Engine_SkipsDisabledRules_IsolatesAThrowingRule_AndKeepsDefinitionMetadata()
    {
        var engine = new TechnicalRuleEngine(new ITechnicalRule[] { new MissingTitleTechRule(), new ThrowingRule() }, NullLogger<TechnicalRuleEngine>.Instance);
        TechnicalRuleDefinition Def(string code, bool enabled, SeoSeverity sev) =>
            new(code, code, "Page Structure", sev, "2.0", enabled, null, "fix it");
        var audit = new TechnicalAuditContext(new[] { Page("/a", title: null) });

        var outcomes = engine.Evaluate(audit, new[]
        {
            Def("TECH-001", true, SeoSeverity.Info), Def("TECH-003", false, SeoSeverity.Error), Def("TECH-099", true, SeoSeverity.Error), Def("TECH-098", true, SeoSeverity.Error)
        }, Guid.NewGuid());

        outcomes.Select(o => o.Rule.RuleCode).Should().Equal("TECH-001", "TECH-099"); // disabled and unimplemented definitions never run
        outcomes[0].Findings.Should().ContainSingle();
        outcomes[0].Rule.Severity.Should().Be(SeoSeverity.Info);
        outcomes[0].Rule.RuleVersion.Should().Be("2.0");
        outcomes[1].Failed.Should().BeTrue();
    }

    [Fact]
    public void Fingerprint_IsStableForTheSameRuleAndUrl_AndDiffersByRule()
    {
        TechnicalRuleEngine.Fingerprint("TECH-001", "https://example.com/a").Should().Be(TechnicalRuleEngine.Fingerprint("TECH-001", "https://example.com/a"));
        TechnicalRuleEngine.Fingerprint("TECH-001", "https://example.com/a").Should().NotBe(TechnicalRuleEngine.Fingerprint("TECH-003", "https://example.com/a"));
    }

    [Fact]
    public void Hreflang_FlagsInvalidCodeMissingSelfMissingReturnAndNonIndexableTargets_ButNotValidSetsOrUncrawledTargets()
    {
        // GAP-08 TECH-011. /a and /b are a valid reciprocal pair (the uncrawled example.it alternate is unknown, not broken).
        var pages = new[]
        {
            Page("/a", hreflang: new[] { H("en-GB", "/a"), H("de", "/b"), H("x-default", "/a"), H("it", "https://example.it/") }),
            Page("/b", hreflang: new[] { H("de", "/b"), H("en-GB", "/a") }),
            Page("/c", hreflang: new[] { H("en-UK", "/c"), H("de", "/d"), H("fr", "/gone"), H("es", "/noidx") }),
            Page("/d", hreflang: new[] { H("de", "/d") }),
            Page("/e", hreflang: new[] { H("en", "/a") }),
            Page("/gone", status: 404, crawlStatus: 2, facts: false),
            Page("/noidx", robots: "noindex")
        };

        var found = new HreflangTechRule().Evaluate(new TechnicalAuditContext(pages), new TechnicalRuleConfig(null)).ToDictionary(f => f.Url, f => f.Evidence);

        found.Keys.Should().BeEquivalentTo("https://example.com/c", "https://example.com/e");
        found["https://example.com/c"].Should().Contain("Invalid hreflang code(s): en-UK")
            .And.Contain("1 alternate(s) do not link back, e.g. https://example.com/d")
            .And.Contain("2 alternate(s) are not indexable").And.NotContain("self-referencing");
        found["https://example.com/e"].Should().Contain("No self-referencing hreflang").And.Contain("do not link back");
    }

    [Theory]
    [InlineData("en", true)]
    [InlineData("en-GB", true)]
    [InlineData("zh-Hant-TW", true)]
    [InlineData("es-419", true)]
    [InlineData("x-default", true)]
    [InlineData("en-UK", false)]
    [InlineData("jp", false)]
    [InlineData("en_US", false)]
    public void HreflangCodes_AcceptIsoLanguageRegionAndXDefault_RejectCommonMistakes(string code, bool valid) =>
        TechnicalHreflangCodes.IsValid(code).Should().Be(valid);

    [Fact]
    public void Https_FlagsAnalyzableHttpPagesOnly()
    {
        var redirected = Page("/old", origin: "http://example.com", chain: new[] { "https://example.com/new" }, final: "https://example.com/new");

        Urls(new HttpsTechRule(), null, Page("/a", origin: "http://example.com"), Page("/b"), redirected).Should().Equal("http://example.com/a");
    }

    [Fact]
    public void MixedContent_FlagsHttpResourcesOnHttpsPages_FallsBackToImagesForOldFacts_AndSkipsHttpPages()
    {
        var pages = new[]
        {
            Page("/css", insecure: new[] { "http://cdn.example.com/a.css" }),
            Page("/old-facts", images: new[] { new TechnicalImage("http://cdn.example.com/a.png", false) }), // no resource list recorded
            Page("/clean", insecure: Array.Empty<string>(), images: new[] { new TechnicalImage("https://cdn.example.com/a.png", false) }),
            Page("/plain", origin: "http://example.com", insecure: new[] { "http://cdn.example.com/a.js" }) // TECH-012's page, not mixed content
        };

        var found = new MixedContentTechRule().Evaluate(new TechnicalAuditContext(pages), new TechnicalRuleConfig(null)).ToList();

        found.Select(f => f.Url).Should().BeEquivalentTo("https://example.com/css", "https://example.com/old-facts");
        found.Single(f => f.Url.EndsWith("/css")).Evidence.Should().Be("1 resource(s) loaded over http://, e.g. http://cdn.example.com/a.css");
    }

    private sealed class ThrowingRule : ITechnicalRule
    {
        public string RuleCode => "TECH-099";
        public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config) => throw new InvalidOperationException("boom");
    }
}
