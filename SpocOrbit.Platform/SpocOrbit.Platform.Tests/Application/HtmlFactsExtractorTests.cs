using System.Text.Json;
using SpocOrbit.Platform.Application.Extraction;
using SpocOrbit.Platform.Domain.Enum;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-003: pure extraction rules (no DB, no network).</summary>
public sealed class HtmlFactsExtractorTests
{
    private const string Url = "https://demo.example.com/products/";

    private const string Page = """
        <!-- <h1>commented out</h1> -->
        <html lang="en"><head>
          <title> Demo &amp; Co </title>
          <meta name="description" content="Great demo">
          <meta name="robots" content="index,follow">
          <meta name="viewport" content="width=device-width">
          <meta property="og:title" content="OG Demo">
          <meta name="twitter:card" content="summary">
          <link rel="canonical" href="/products">
          <link rel="alternate" hreflang="hi" href="/hi/products">
          <script type="application/ld+json">{"@context":"https://schema.org","@type":"Organization","name":"Demo"}</script>
          <script type="application/ld+json">{ not json </script>
        </head><body>
          <nav><a href="/menu">Menu</a></nav>
          <main>
            <h1>Hello</h1><h2>Sub</h2>
            <p>One two three four five.</p>
            <img src="/a.png" alt="A" width="10" height="20" loading="lazy"><img src="b.png">
            <a href="/about#team">About us</a>
            <a href="https://other.com/x" rel="nofollow noopener">Other</a>
            <a href="mailto:a@b.c">Mail</a>
          </main>
        </body></html>
        """;

    [Fact]
    public void Extract_ReturnsMetadataHeadingsImagesLinksAndStructuredData()
    {
        var f = HtmlFactsExtractor.Extract(Page, Url, "text/html; charset=utf-8",
            new Dictionary<string, string> { ["X-Robots-Tag"] = "noarchive", ["Set-Cookie"] = "secret=1" });

        f.Status.Should().Be(ExtractionStatus.Completed);
        f.Version.Should().Be(HtmlFactsExtractor.Version);
        f.PageTitle.Should().Be("Demo & Co");
        f.MetaDescription.Should().Be("Great demo");
        f.RobotsMeta.Should().Be("index,follow");
        f.XRobotsTag.Should().Be("noarchive");
        f.Language.Should().Be("en");
        f.Viewport.Should().Be("width=device-width");
        f.CanonicalUrl.Should().Be("https://demo.example.com/products");
        f.HreflangJson.Should().Contain("\"hreflang\":\"hi\"").And.Contain("https://demo.example.com/hi/products");
        f.OpenGraphJson.Should().Contain("og:title");
        f.SocialMetadataJson.Should().Contain("twitter:card");

        var headings = JsonDocument.Parse(f.HeadingsJson!).RootElement;
        headings.GetArrayLength().Should().Be(2); // the commented-out <h1> is ignored
        headings[0].GetProperty("level").GetInt32().Should().Be(1);
        headings[1].GetProperty("order").GetInt32().Should().Be(2);

        var images = JsonDocument.Parse(f.ImagesJson!).RootElement;
        images[0].GetProperty("altMissing").GetBoolean().Should().BeFalse();
        images[0].GetProperty("loading").GetString().Should().Be("lazy");
        images[1].GetProperty("altMissing").GetBoolean().Should().BeTrue();

        // mailto: is not a link; fragment dropped; internal vs external by host; nofollow detected.
        var links = JsonDocument.Parse(f.LinksJson!).RootElement.EnumerateArray().ToList();
        links.Should().HaveCount(3); // /menu, /about, other.com
        links.Single(l => l.GetProperty("url").GetString() == "https://demo.example.com/about").GetProperty("type").GetString().Should().Be("internal");
        var external = links.Single(l => l.GetProperty("type").GetString() == "external");
        external.GetProperty("nofollow").GetBoolean().Should().BeTrue();

        // JSON-LD: one valid with its schema.org type, one invalid reported as a safe error (page still Completed).
        var sd = JsonDocument.Parse(f.StructuredDataJson!).RootElement;
        sd[0].GetProperty("types")[0].GetString().Should().Be("Organization");
        sd[1].GetProperty("valid").GetBoolean().Should().BeFalse();

        // Main content only (nav excluded): Hello Sub One two three four five About us Other Mail = 11 words.
        f.WordCount.Should().Be(11);

        // Sensitive headers never reach the stored response headers.
        f.ResponseHeadersJson.Should().Contain("x-robots-tag").And.NotContainEquivalentOf("cookie");
    }

    [Fact]
    public void Extract_IsDeterministic_AndHashChangesWithContent()
    {
        var a = HtmlFactsExtractor.Extract(Page, Url, "text/html", null);
        var b = HtmlFactsExtractor.Extract(Page, Url, "text/html", null);
        var changed = HtmlFactsExtractor.Extract(Page.Replace("Hello", "Goodbye"), Url, "text/html", null);

        a.Should().BeEquivalentTo(b);
        a.ContentHash.Should().NotBeNullOrEmpty().And.NotBe(changed.ContentHash);
    }

    [Fact]
    public void Extract_MissingElementsOrMalformedHtml_StaysCompletedWithEmptyCollections()
    {
        var f = HtmlFactsExtractor.Extract("<html><body><p>just <b>text", Url, null, null);

        f.Status.Should().Be(ExtractionStatus.Completed);
        f.PageTitle.Should().BeNull();
        f.CanonicalUrl.Should().BeNull();
        f.HeadingsJson.Should().Be("[]");
        f.OpenGraphJson.Should().Be("{}");
        f.WordCount.Should().Be(2);
    }

    [Fact]
    public void Extract_ReturnsTheMainContentText_WithoutNavigationOrMarkup_OneBlockPerLine()
    {
        const string html = "<html><body><nav>Menu Home</nav><header>Site header</header><main><h1>Title</h1><p>First  paragraph.</p><p>Second &amp; last.</p></main>"
                            + "<footer>Copyright</footer></body></html>";

        var f = HtmlFactsExtractor.Extract(html, Url, "text/html", null);

        f.MainContentText.Should().Be("Title\nFirst paragraph.\nSecond & last.");
        f.MainContentText.Should().NotContain("Menu").And.NotContain("Copyright").And.NotContain("<");
        f.WordCount.Should().Be(5, "the word count still describes the same main content");
    }

    [Theory]
    [InlineData("application/pdf", "%PDF", HtmlFactsExtractor.NonHtmlCode)]
    [InlineData("text/html", "   ", HtmlFactsExtractor.EmptyHtmlCode)]
    public void Extract_NonHtmlOrEmpty_IsSkippedWithACode(string contentType, string body, string code)
    {
        var f = HtmlFactsExtractor.Extract(body, Url, contentType, null);

        f.Status.Should().Be(ExtractionStatus.Skipped);
        f.ErrorCode.Should().Be(code);
    }

    [Fact]
    public void Extract_RecordsHttpResourcesThePageLoads_NotPlainLinksOrAlternates()
    {
        // GAP-08: input of TECH-013 (mixed content).
        const string html = """
            <html><head>
              <link rel="stylesheet" href="http://cdn.example.com/a.css">
              <link rel="alternate" hreflang="de" href="http://example.de/">
              <script src="http://cdn.example.com/a.js"></script>
            </head><body>
              <img src="https://cdn.example.com/ok.png" alt="">
              <a href="http://other.com/">Other site</a>
            </body></html>
            """;

        var f = HtmlFactsExtractor.Extract(html, "https://example.com/", "text/html", null);

        JsonSerializer.Deserialize<string[]>(f.InsecureResourcesJson!).Should()
            .Equal("http://cdn.example.com/a.css", "http://cdn.example.com/a.js");
    }
}
