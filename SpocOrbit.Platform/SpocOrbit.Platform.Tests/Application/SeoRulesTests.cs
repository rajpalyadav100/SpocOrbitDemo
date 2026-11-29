using SpocOrbit.Platform.Application.Models.Seo;
using SpocOrbit.Platform.Application.Seo;
using SpocOrbit.Platform.Application.Seo.Rules;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Fixture-based tests for every MVP SEO rule (DG-SEO-001): positive (issue present), negative
/// (clean page) and edge cases. Rules are pure, so these run with no I/O.
/// </summary>
public sealed class SeoRulesTests
{
    private static readonly Uri Root = new("https://example.com");

    private static SeoPageContext Ctx(string? html, string url = "https://example.com/p", int? status = 200, string? requested = null)
        => new(requested ?? url, url, status, html, Root);

    private static string[] Codes(IRule rule, SeoPageContext ctx)
        => rule.Evaluate(ctx).Select(f => f.RuleCode).ToArray();

    // ---- Title ----
    [Fact] public void Title_Missing() => Codes(new TitleRule(), Ctx("<html></html>")).Should().Contain("SEO_TITLE_MISSING");
    [Fact] public void Title_Short() => Codes(new TitleRule(), Ctx("<title>Hello</title>")).Should().Contain("SEO_TITLE_SHORT");
    [Fact] public void Title_Long() => Codes(new TitleRule(), Ctx($"<title>{new string('a', 70)}</title>")).Should().Contain("SEO_TITLE_LONG");
    [Fact] public void Title_Good() => Codes(new TitleRule(), Ctx($"<title>{new string('a', 45)}</title>")).Should().BeEmpty();

    // ---- Meta description ----
    [Fact] public void MetaDesc_Missing() => Codes(new MetaDescriptionRule(), Ctx("<html></html>")).Should().Contain("SEO_META_DESC_MISSING");
    [Fact] public void MetaDesc_Length() => Codes(new MetaDescriptionRule(), Ctx("<meta name=\"description\" content=\"too short\">")).Should().Contain("SEO_META_DESC_LENGTH");
    [Fact] public void MetaDesc_Good() => Codes(new MetaDescriptionRule(), Ctx($"<meta name=\"description\" content=\"{new string('a', 100)}\">")).Should().BeEmpty();

    // ---- H1 ----
    [Fact] public void H1_Missing() => Codes(new H1Rule(), Ctx("<html><h2>x</h2></html>")).Should().Contain("SEO_H1_MISSING");
    [Fact] public void H1_Multiple() => Codes(new H1Rule(), Ctx("<h1>a</h1><h1>b</h1>")).Should().Contain("SEO_H1_MULTIPLE");
    [Fact] public void H1_Single() => Codes(new H1Rule(), Ctx("<h1>a</h1>")).Should().BeEmpty();

    // ---- Canonical ----
    [Fact] public void Canonical_Missing() => Codes(new CanonicalRule(), Ctx("<html></html>")).Should().Contain("SEO_CANONICAL_MISSING");
    [Fact] public void Canonical_Mismatch() => Codes(new CanonicalRule(), Ctx("<link rel=\"canonical\" href=\"https://example.com/other\">")).Should().Contain("SEO_CANONICAL_MISMATCH");
    [Fact] public void Canonical_Self() => Codes(new CanonicalRule(), Ctx("<link rel=\"canonical\" href=\"https://example.com/p\">")).Should().BeEmpty();

    // ---- Robots ----
    [Fact] public void Robots_Noindex() => Codes(new RobotsIndexabilityRule(), Ctx("<meta name=\"robots\" content=\"noindex,follow\">")).Should().Contain("SEO_NOINDEX");
    [Fact] public void Robots_Indexable() => Codes(new RobotsIndexabilityRule(), Ctx("<meta name=\"robots\" content=\"index,follow\">")).Should().BeEmpty();

    // ---- Redirect ----
    [Fact] public void Redirect_Detected() => Codes(new RedirectRule(), Ctx("<html/>", url: "https://example.com/final", requested: "https://example.com/start")).Should().Contain("SEO_REDIRECT");
    [Fact] public void Redirect_None() => Codes(new RedirectRule(), Ctx("<html/>", url: "https://example.com/p", requested: "https://example.com/p")).Should().BeEmpty();

    // ---- Broken page ----
    [Fact] public void Broken_4xx() => Codes(new BrokenPageRule(), Ctx("", status: 404)).Should().Contain("SEO_BROKEN_PAGE");
    [Fact] public void Broken_Ok() => Codes(new BrokenPageRule(), Ctx("", status: 200)).Should().BeEmpty();

    // ---- Internal links ----
    [Fact] public void InternalLinks_None() => Codes(new InternalLinkRule(), Ctx("<a href=\"https://other.com/x\">ext</a>")).Should().Contain("SEO_NO_INTERNAL_LINKS");
    [Fact] public void InternalLinks_Present() => Codes(new InternalLinkRule(), Ctx("<a href=\"/about\">about</a>")).Should().BeEmpty();

    // ---- Image alt ----
    [Fact] public void ImgAlt_Missing() => Codes(new ImageAltRule(), Ctx("<img src=\"a.png\">")).Should().Contain("SEO_IMG_ALT_MISSING");
    [Fact] public void ImgAlt_Present() => Codes(new ImageAltRule(), Ctx("<img src=\"a.png\" alt=\"logo\">")).Should().BeEmpty();

    // ---- HTTPS ----
    [Fact] public void Https_NotHttps() => Codes(new HttpsRule(), Ctx("<html/>", url: "http://example.com/p")).Should().Contain("SEO_NOT_HTTPS");
    [Fact] public void Https_MixedContent() => Codes(new HttpsRule(), Ctx("<img src=\"http://cdn.com/a.png\">", url: "https://example.com/p")).Should().Contain("SEO_MIXED_CONTENT");
    [Fact] public void Https_Clean() => Codes(new HttpsRule(), Ctx("<img src=\"https://cdn.com/a.png\">", url: "https://example.com/p")).Should().BeEmpty();
    [Fact]
    public void Https_PlainOutboundLinkToHttpSite_IsNotMixedContent()
    {
        // Regression: an ordinary <a href="http://..."> hyperlink is not mixed content — browsers
        // never warn about it, only actively-loaded subresources (img/script/iframe/link stylesheet
        // etc.). The old regex matched any href, so a page with a normal outbound link to a non-HTTPS
        // site could never pass this rule — Fix Verification would report "still detected" forever
        // with nothing genuinely fixable.
        Codes(new HttpsRule(), Ctx("<a href=\"http://example.org/legacy-page\">old site</a>", url: "https://example.com/p"))
            .Should().NotContain("SEO_MIXED_CONTENT");
    }
    [Fact]
    public void Https_StylesheetLinkOverHttp_IsMixedContent()
    {
        // <link href="..."> IS a real subresource load (stylesheet/preload/manifest) when it's on a
        // <link> tag specifically — distinct from an <a> tag's href, which is navigation, not a load.
        Codes(new HttpsRule(), Ctx("<link rel=\"stylesheet\" href=\"http://cdn.com/style.css\">", url: "https://example.com/p"))
            .Should().Contain("SEO_MIXED_CONTENT");
    }

    // ---- Structured data ----
    [Fact] public void StructuredData_Missing() => Codes(new StructuredDataRule(), Ctx("<html></html>")).Should().Contain("SEO_STRUCTURED_DATA_MISSING");
    [Fact] public void StructuredData_Invalid() => Codes(new StructuredDataRule(), Ctx("<script type=\"application/ld+json\">{ not json }</script>")).Should().Contain("SEO_STRUCTURED_DATA_INVALID");
    [Fact] public void StructuredData_Valid() => Codes(new StructuredDataRule(), Ctx("<script type=\"application/ld+json\">{\"@context\":\"https://schema.org\"}</script>")).Should().BeEmpty();
}
