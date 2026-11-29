using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Seo.Links;
using SpocOrbit.Platform.Domain.Enum;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-007: pure tests of URL normalization and internal/external classification, the LINK-001..006 and IMG-001..004 rules (validation failures are
/// never broken links, orphans are candidates with coverage evidence, decorative images are not errors), rule versioning and engine isolation.</summary>
public sealed class LinkImageRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Uri Site = new("https://example.com");

    private static LinkPage Pg(string path, int? status = 200, string? source = "InternalLink", string? canonical = null, string? finalUrl = null) => new()
    {
        CrawlPageId = Guid.NewGuid(), Url = "https://example.com" + path, FinalUrl = finalUrl, CrawlStatus = (int)CrawlPageStatus.Fetched, StatusCode = status,
        DiscoverySource = source, ExtractionStatus = 1, CanonicalUrl = canonical
    };

    private static LinkRecord Lk(LinkPage from, string target, Guid? targetPage = null, int check = LinkCheckStatuses.Checked, int? http = 200, int? hops = 0,
        string? final = null, bool? broken = false) => new()
    {
        Id = Guid.NewGuid(), SourcePageId = from.CrawlPageId, SourceUrl = from.Url, TargetUrl = target, NormalizedTarget = target, TargetPageId = targetPage,
        LinkType = LinkTypes.Internal, CheckStatus = check, HttpStatus = http, Hops = hops, FinalUrl = final, IsBroken = broken
    };

    private static ImageRecord Img(LinkPage page, string url, string? alt, int? w = 100, int? h = 100, long? size = null, int? nw = null, int? nh = null) => new()
    {
        Id = Guid.NewGuid(), PageId = page.CrawlPageId, PageUrl = page.Url, ImageUrl = url, AltText = alt, IsDecorativeCandidate = alt is { Length: 0 },
        WidthAttribute = w, HeightAttribute = h, FileSizeBytes = size, NaturalWidth = nw, NaturalHeight = nh
    };

    private static LinkImageAuditContext Ctx(IReadOnlyList<LinkPage> pages, IReadOnlyList<LinkRecord>? links = null, IReadOnlyList<ImageRecord>? images = null) =>
        new(pages, links ?? Array.Empty<LinkRecord>(), images ?? Array.Empty<ImageRecord>(), new LinksImagesOptions(), Now);

    [Fact]
    public void Catalog_DefinesTheApprovedRules_WithOneVersion_AndNoInventedImageRules()
    {
        LinkImageRuleCatalog.Definitions.Select(d => d.RuleCode).Should().Equal("LINK-001", "LINK-002", "LINK-003", "LINK-004", "LINK-005", "LINK-006",
            "IMG-001", "IMG-002", "IMG-003", "IMG-004");
        LinkImageRuleCatalog.Definitions.Should().OnlyContain(d => d.RuleVersion == LinkImageRuleCatalog.Version && d.Recommendation.Length > 0);
        LinkImageRuleCatalog.Find("LINK-001")!.Severity.Should().Be(SeoSeverity.Error);
        LinkImageRuleCatalog.Find("LINK-003")!.RuleName.Should().Contain("Candidate");
    }

    [Theory]
    [InlineData("https://example.com/a", true)]
    [InlineData("https://www.example.com/a", true)]
    [InlineData("https://blog.example.com/a", true)]
    [InlineData("https://example.com.evil.com/a", false)]
    [InlineData("https://notexample.com/a", false)]
    [InlineData("https://other.com/example.com", false)]
    public void Classification_UsesHostComparison_NeverASubstringOfTheUrl(string target, bool internalLink)
    {
        var json = $"[{{\"url\":\"{target}\",\"text\":\"t\"}}]";
        LinkExtraction.ParseLinks(json, Site, allowSubdomains: true, allowedDomains: null).Single().Internal.Should().Be(internalLink);
    }

    [Fact]
    public void Classification_HonoursSubdomainSetting_AndAllowedDomains()
    {
        const string json = "[{\"url\":\"https://blog.example.com/a\",\"text\":\"t\"},{\"url\":\"https://docs.partner.io/a\",\"text\":\"t\"}]";
        var strict = LinkExtraction.ParseLinks(json, Site, allowSubdomains: false, allowedDomains: null);
        strict.Select(l => l.Internal).Should().Equal(false, false);

        var allowed = LinkExtraction.ParseLinks(json, Site, allowSubdomains: false, allowedDomains: new[] { "partner.io" });
        allowed.Select(l => l.Internal).Should().Equal(false, true);
    }

    [Fact]
    public void Normalization_LowercasesHost_DropsPortFragmentAndSlash_KeepsQuery_AndDeduplicates()
    {
        const string json = "[{\"url\":\"HTTPS://Example.COM:443/Path/#frag\",\"text\":\"x\"},{\"url\":\"https://example.com/Path\",\"text\":\"x\"},"
                            + "{\"url\":\"https://example.com/q?b=2&a=1\",\"text\":\"x\"}]";
        var links = LinkExtraction.ParseLinks(json, Site, true, null);
        links.Select(l => l.NormalizedTarget).Should().Equal("https://example.com/Path", "https://example.com/q?b=2&a=1");
    }

    [Fact]
    public void Broken_IsReportedOnlyWhenConfirmed_AndCarriesSourceTargetAndStatus()
    {
        var src = Pg("/");
        var confirmed = Lk(src, "https://example.com/gone", http: 404, broken: true);
        var timedOut = Lk(src, "https://example.com/slow", check: LinkCheckStatuses.Failed, http: null, broken: null);
        var external = Lk(src, "https://other.com/x", http: 404, broken: true);
        external.LinkType = LinkTypes.External;

        var hit = new BrokenInternalLinkRule().Evaluate(Ctx(new[] { src }, new[] { confirmed, timedOut, external })).Single();
        hit.Url.Should().Be(src.Url);
        hit.TargetUrl.Should().Be("https://example.com/gone");
        hit.HttpStatus.Should().Be(404);
        hit.Evidence.Should().Contain("404");
    }

    [Fact]
    public void Redirects_ReportOriginalFinalAndHops_AndChainsOverTheLimitAreExcessive()
    {
        var src = Pg("/");
        var single = Lk(src, "https://example.com/old", http: 200, hops: 1, final: "https://example.com/new");
        var chain = Lk(src, "https://example.com/a", http: 200, hops: 3, final: "https://example.com/c");
        var ctx = Ctx(new[] { src }, new[] { single, chain });

        new RedirectingInternalLinkRule().Evaluate(ctx).Select(f => f.TargetUrl).Should().BeEquivalentTo("https://example.com/old", "https://example.com/a");
        var excessive = new ExcessiveRedirectChainRule().Evaluate(ctx).Single();
        excessive.TargetUrl.Should().Be("https://example.com/a");
        excessive.FinalUrl.Should().Be("https://example.com/c");
        excessive.Hops.Should().Be(3);

        var tuned = new LinksImagesOptions { ExcessiveRedirectHops = 3 };
        new ExcessiveRedirectChainRule().Evaluate(new LinkImageAuditContext(new[] { src }, new[] { chain }, Array.Empty<ImageRecord>(), tuned, Now)).Should().BeEmpty();
    }

    [Fact]
    public void Orphan_IsACandidateWithCoverageEvidence_ExcludesHomepageAndUnevaluatedPages_AndNeedsLinkData()
    {
        var home = Pg("/", source: "Homepage");
        var linked = Pg("/linked");
        var orphan = Pg("/orphan", source: "Sitemap");
        var errored = Pg("/error", status: 500);
        var links = new[] { Lk(home, linked.Url, linked.CrawlPageId) };
        var ctx = Ctx(new[] { home, linked, orphan, errored }, links);

        var hits = new OrphanPageCandidateRule().Evaluate(ctx).ToList();
        hits.Should().ContainSingle().Which.Url.Should().Be(orphan.Url);
        hits[0].Evidence.Should().Contain("candidate").And.Contain("Crawl coverage").And.Contain("Sitemap");

        new OrphanPageCandidateRule().Evaluate(Ctx(new[] { home, orphan })).Should().BeEmpty("no extracted links means nothing can be said about incoming links");
    }

    [Fact]
    public void LowInternalLinks_FlagsPagesBelowTheThreshold_ButNotOrphans()
    {
        var home = Pg("/", source: "Homepage");
        var one = Pg("/one");
        var many = Pg("/many");
        var other = Pg("/other");
        var links = new[]
        {
            Lk(home, one.Url, one.CrawlPageId), Lk(home, many.Url, many.CrawlPageId), Lk(other, many.Url, many.CrawlPageId), Lk(one, other.Url, other.CrawlPageId)
        };

        new LowInternalLinksRule().Evaluate(Ctx(new[] { home, one, many, other }, links)).Select(f => f.Url).Should().BeEquivalentTo(one.Url, other.Url);
    }

    [Fact]
    public void NonCanonical_FlagsLinksToAVariantWhoseCanonicalDiffers()
    {
        var src = Pg("/");
        var variant = Pg("/product?color=red", canonical: "https://example.com/product");
        var self = Pg("/product", canonical: "https://example.com/product");

        var hits = new NonCanonicalInternalLinkRule().Evaluate(Ctx(new[] { src, variant, self },
            new[] { Lk(src, variant.Url, variant.CrawlPageId), Lk(src, self.Url, self.CrawlPageId) })).ToList();
        hits.Should().ContainSingle().Which.TargetUrl.Should().Be(variant.Url);
    }

    [Fact]
    public void Alt_MissingAndNonDescriptiveAreReported_ButDecorativeEmptyAltIsNot()
    {
        var page = Pg("/");
        var images = new[]
        {
            Img(page, "https://example.com/a.png", alt: null),
            Img(page, "https://example.com/b.png", alt: string.Empty),
            Img(page, "https://example.com/c.png", alt: "image"),
            Img(page, "https://example.com/d.png", alt: "IMG_2041.jpg"),
            Img(page, "https://example.com/e.png", alt: "Team at the 2026 summit")
        };

        new MissingAltAttributeRule().Evaluate(Ctx(new[] { page }, images: images)).Select(f => f.ImageUrl)
            .Should().BeEquivalentTo("https://example.com/a.png", "https://example.com/c.png", "https://example.com/d.png");
    }

    [Fact]
    public void ImagePayloadDimensionsAndSize_UseValidationEvidenceAndConfiguredThresholds()
    {
        var page = Pg("/");
        var large = Img(page, "https://example.com/large.png", "a", size: 900 * 1024, nw: 4000, nh: 3000, w: 800, h: 600);
        var fine = Img(page, "https://example.com/fine.png", "b", size: 10 * 1024, nw: 900, nh: 700, w: 800, h: 600);
        var unvalidated = Img(page, "https://example.com/unknown.png", "c", w: null, h: 50); // no size, no natural dimensions, no width
        var ctx = Ctx(new[] { page }, images: new[] { large, fine, unvalidated });

        new LargeImagePayloadRule().Evaluate(ctx).Select(f => f.ImageUrl).Should().Equal("https://example.com/large.png");
        new NonOptimalDimensionsRule().Evaluate(ctx).Select(f => f.ImageUrl).Should().Equal("https://example.com/large.png");
        new MissingWidthHeightRule().Evaluate(ctx).Select(f => f.ImageUrl).Should().Equal("https://example.com/unknown.png");
    }

    [Fact]
    public void Engine_IsolatesAThrowingRule_AndFingerprintsAreStable()
    {
        var page = Pg("/");
        var engine = new LinkImageRuleEngine(new ILinkImageRule[] { new ThrowingRule(), new MissingWidthHeightRule() }, NullLogger<LinkImageRuleEngine>.Instance);
        var outcomes = engine.Evaluate(Ctx(new[] { page }, images: new[] { Img(page, "https://example.com/a.png", "a", w: null) }),
            LinkImageRuleCatalog.Definitions.Where(d => d.RuleCode is "LINK-001" or "IMG-004").ToList()).ToList();

        outcomes.Single(o => o.Rule.RuleCode == "LINK-001").Failed.Should().BeTrue();
        outcomes.Single(o => o.Rule.RuleCode == "IMG-004").Findings.Should().ContainSingle();
        LinkImageRuleEngine.Fingerprint("IMG-004", page.Url, "k").Should().Be(LinkImageRuleEngine.Fingerprint("IMG-004", page.Url, "k"));
        LinkImageRuleEngine.Fingerprint("IMG-004", page.Url, "k").Should().NotBe(LinkImageRuleEngine.Fingerprint("IMG-004", page.Url, "other"));
    }

    private sealed class ThrowingRule : ILinkImageRule
    {
        public string RuleCode => "LINK-001";
        public IEnumerable<LinkImageFinding> Evaluate(LinkImageAuditContext audit) => throw new InvalidOperationException("boom");
    }
}
