using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.Common.Net;
using SpocOrbit.Platform.Tests.TestSupport;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// DG-ON-002 pure-logic tests: URL normalisation policy, robots.txt, sitemap parsing/discovery, configuration limits and
/// seed-URL rules, progress percent, and the host-name SSRF rule. No network, no DB.
/// </summary>
public sealed class CrawlOrchestrationHelpersTests
{
    // ---- URL normalisation and deduplication keys ----

    [Theory]
    [InlineData("https://Example.com/a?utm_source=x&b=2&a=1&gclid=z#frag", "https://example.com/a?a=1&b=2")]
    [InlineData("https://example.com/a?utm_medium=m", "https://example.com/a")]
    public void NormalizeForCrawl_DropsTrackingParams_AndSortsQuery(string raw, string expected)
        => UrlNormalizer.NormalizeForCrawl(raw).Should().Be(expected);

    [Theory]
    [InlineData("ftp://example.com/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pw@example.com/x")]
    public void NormalizeForCrawl_RejectsUnsupportedSchemesAndCredentials(string raw)
        => UrlNormalizer.NormalizeForCrawl(raw).Should().BeNull();

    [Fact]
    public void NormalizeForCrawl_ResolvesRelativeLinkAgainstSourcePage()
        => UrlNormalizer.NormalizeForCrawl("../x?utm_source=a", new Uri("https://example.com/a/b/")).Should().Be("https://example.com/a/x");

    // ---- DG-CRAWL-XXX: crawl identity ----

    private static readonly Uri Site = new("https://example.com/");

    private static string? Identity(string raw) => UrlNormalizer.IdentityKey(UrlNormalizer.NormalizeForCrawl(raw, Site), Site);

    [Theory]
    [InlineData("http://example.com/about")]
    [InlineData("https://www.example.com/about")]
    [InlineData("https://EXAMPLE.com/about/")]
    [InlineData("https://example.com:443/about#team")]
    [InlineData("https://example.com/about?utm_source=x")]
    public void IdentityKey_EquivalentVariants_AreOnePage(string variant)
        => Identity(variant).Should().Be(Identity("https://example.com/about"));

    [Fact]
    public void IdentityKey_DistinctQueryOrPath_StayDistinctPages()
    {
        Identity("https://example.com/list?page=2").Should().NotBe(Identity("https://example.com/list?page=3"));
        Identity("https://example.com/list?page=2").Should().NotBe(Identity("https://example.com/list"));
        Identity("https://example.com/About").Should().NotBe(Identity("https://example.com/about")); // path case is significant
    }

    [Fact]
    public void Normalize_TrailingSlashIsTrimmedFromPathOnly_NeverFromQuery()
    {
        UrlNormalizer.Normalize("https://example.com/a/?next=/b/").Should().Be("https://example.com/a?next=/b/");
        UrlNormalizer.Normalize("https://example.com/?q=1").Should().Be("https://example.com/?q=1");
    }

    // ---- robots.txt ----

    [Fact]
    public void Robots_LongestMatchingRuleWins()
    {
        var policy = RobotsPolicy.Parse("User-agent: *\nDisallow: /private\nAllow: /private/public", "SpocOrbitBot");

        policy.IsAllowed("/private/secret").Should().BeFalse();
        policy.IsAllowed("/private/public/page").Should().BeTrue();
        policy.IsAllowed("/open").Should().BeTrue();
    }

    [Fact]
    public void Robots_SpecificUserAgentGroupBeatsWildcard_AndSitemapsAreCollected()
    {
        var policy = RobotsPolicy.Parse(
            "User-agent: SpocOrbitBot\nDisallow: /bot\n\nUser-agent: *\nDisallow: /\n\nSitemap: https://example.com/s.xml", "SpocOrbitBot/1.0");

        policy.IsAllowed("/anything").Should().BeTrue();
        policy.IsAllowed("/bot").Should().BeFalse();
        policy.Sitemaps.Should().Equal("https://example.com/s.xml");
    }

    [Fact]
    public void Robots_FetchOutcome_4xxAllowsAll_5xxDisallowsAll()
    {
        RobotsPolicy.FromFetch(404, null, "SpocOrbitBot").IsAllowed("/x").Should().BeTrue();
        RobotsPolicy.FromFetch(503, null, "SpocOrbitBot").IsAllowed("/x").Should().BeFalse();
    }

    // ---- sitemap parsing and discovery ----

    [Fact]
    public void SitemapParser_ReadsUrlsetAndIndex_AndRejectsDtd()
    {
        var urlset = SitemapParser.Parse("<urlset><url><loc>https://example.com/a</loc></url><url><loc>https://example.com/b</loc></url></urlset>");
        urlset.IsIndex.Should().BeFalse();
        urlset.Locations.Should().Equal("https://example.com/a", "https://example.com/b");

        var index = SitemapParser.Parse("<sitemapindex><sitemap><loc>https://example.com/s1.xml</loc></sitemap></sitemapindex>");
        index.IsIndex.Should().BeTrue();
        index.Locations.Should().Equal("https://example.com/s1.xml");

        SitemapParser.Parse("<!DOCTYPE x [<!ENTITY a \"b\">]><urlset/>").Error.Should().NotBeNull();
    }

    [Fact]
    public async Task SitemapDiscovery_FollowsIndex_KeepsInScopeUrls_AndReportsBrokenSitemapWithoutFailing()
    {
        var text = new FakeTextResourceFetcher();
        text.Responses["https://example.com/index.xml"] = (200,
            "<sitemapindex><sitemap><loc>https://example.com/ok.xml</loc></sitemap><sitemap><loc>https://example.com/broken.xml</loc></sitemap></sitemapindex>");
        text.Responses["https://example.com/ok.xml"] = (200,
            "<urlset><url><loc>https://example.com/in</loc></url><url><loc>https://other.com/out</loc></url></urlset>");
        text.Responses["https://example.com/broken.xml"] = (200, "<urlset");

        var result = await new SitemapDiscovery(text, new CrawlerOptions()).DiscoverAsync(
            new Uri("https://example.com/"), new[] { "https://example.com/index.xml" }, u => u.Host == "example.com", 100, default);

        result.Urls.Should().Equal("https://example.com/in");
        result.Problems.Should().NotBeEmpty();
    }

    // ---- configuration limits and seed URLs ----

    [Fact]
    public void ValidateLimits_RejectsValuesAboveServerMaximumsAndPlanLimit()
    {
        var o = new CrawlerOptions();
        var overServer = new SpocOrbit.Platform.Application.Models.Crawl.CrawlLimitsDto(o.ServerMaxPages + 1, 2, 60, 1_048_576, 2, 1m);
        CrawlConfigurationRules.ValidateLimits(overServer, o, null).Should().ContainKey("limits.maxPages");

        var overPlan = overServer with { MaxPages = 100 };
        CrawlConfigurationRules.ValidateLimits(overPlan, o, 25).Should().ContainKey("limits.maxPages");

        CrawlConfigurationRules.ValidateLimits(overPlan, o, 500).Should().BeEmpty();
    }

    [Fact]
    public void Clamp_AppliesServerMaximumsAndPlanLimit()
    {
        var o = new CrawlerOptions();
        var clamped = CrawlConfigurationRules.Clamp(
            new SpocOrbit.Platform.Application.Models.Crawl.CrawlLimitsDto(999_999, 99, 999_999, long.MaxValue, 99, 99m), o, planMaxPages: 25);

        clamped.MaxPages.Should().Be(25);
        clamped.MaxDepth.Should().Be(o.ServerMaxDepth);
        clamped.MaxConcurrency.Should().Be(o.ServerMaxConcurrency);
        clamped.RequestsPerHostSecond.Should().Be(o.ServerMaxRequestsPerHostSecond);
    }

    // DG-CRAWL-XXX: an unconfigured website defaults to its plan allowance, not the global CrawlerOptions.MaxPages.
    [Fact]
    public void Defaults_WithPlanLimit_UsePlanAllowance_WithinServerCeiling()
    {
        var o = new CrawlerOptions { MaxPages = 50, ServerMaxPages = 5000 };

        CrawlConfigurationRules.Defaults(o, planMaxPages: 2000).MaxPages.Should().Be(2000);
        CrawlConfigurationRules.Defaults(o, planMaxPages: 100_000).MaxPages.Should().Be(5000);
        CrawlConfigurationRules.Defaults(o).MaxPages.Should().Be(50);
    }

    [Fact]
    public void ValidateSeedUrls_AcceptsInScope_RejectsIpLiteralCredentialsAndForeignHosts()
    {
        var site = new Uri("https://example.com/");
        var o = new CrawlerOptions();

        var (ok, okErrors) = CrawlConfigurationRules.ValidateSeedUrls(
            new[] { "https://example.com/Products?utm_source=x", "https://example.com/Products" }, site, Array.Empty<string>(), o);
        okErrors.Should().BeEmpty();
        ok.Should().ContainSingle(); // normalised and de-duplicated

        foreach (var bad in new[] { "http://127.0.0.1/x", "https://user:pw@example.com/x", "https://other.com/x" })
        {
            CrawlConfigurationRules.ValidateSeedUrls(new[] { bad }, site, Array.Empty<string>(), o).Errors.Should().ContainKey("seedUrls");
        }

        CrawlConfigurationRules.ValidateSeedUrls(new[] { "https://partner.com/x" }, site, new[] { "partner.com" }, o).Errors.Should().BeEmpty();
    }

    // ---- progress ----

    [Theory]
    [InlineData(CrawlJobStatus.Completed, 10, 2, 0, 0, 100)]
    [InlineData(CrawlJobStatus.Pending, 10, 0, 0, 0, 0)]
    [InlineData(CrawlJobStatus.Running, 10, 4, 1, 0, 50)]
    [InlineData(CrawlJobStatus.Running, 4, 3, 1, 0, 99)] // never 100 until the job actually completes
    public void Progress_IsCalculatedFromProcessedOverDiscovered(CrawlJobStatus status, int discovered, int crawled, int skipped, int failed, int expected)
        => CrawlProgress.Percent(status, discovered, crawled, skipped, failed).Should().Be(expected);

    // ---- SSRF host-name rule ----

    [Theory]
    [InlineData("localhost")]
    [InlineData("metadata.google.internal")]
    [InlineData("intranet")]
    [InlineData("db.corp")]
    public async Task SsrfGuard_BlocksInternalHostNames_BeforeAnyDnsLookup(string host)
    {
        HostPolicy.IsForbiddenHostName(host).Should().BeTrue();
        await FluentActions.Awaiting(() => SsrfGuard.EnsurePublicHostAsync(host, default)).Should().ThrowAsync<SsrfBlockedException>();
    }

    [Fact]
    public void HostPolicy_PublicNameIsNotForbidden() => HostPolicy.IsForbiddenHostName("www.example.com").Should().BeFalse();
}
