using FluentAssertions;
using SpocOrbit.Platform.Application.Crawling;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>BE-ON-008: the sitemap XML parser reads URL and index entries with their metadata, reports line/column evidence for malformed XML (never the payload),
/// rejects DTDs/external entities (XXE) and caps the entry count.</summary>
public sealed class SitemapXmlParserTests
{
    private const string Ns = "xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\"";

    [Fact]
    public void Parse_UrlSet_ReadsLocAndMetadata_AndIgnoresExtensionElements()
    {
        var xml = $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><urlset {Ns} xmlns:image=\"http://www.google.com/schemas/sitemap-image/1.1\">"
                  + "<url><loc> https://example.com/a </loc><lastmod>2026-01-05</lastmod><changefreq>daily</changefreq><priority>0.8</priority>"
                  + "<image:image><image:loc>https://example.com/a.png</image:loc></image:image></url>"
                  + "<url><loc>https://example.com/b</loc></url></urlset>";

        var doc = SitemapXmlParser.Parse(xml, 100);

        doc.Error.Should().BeNull();
        doc.IsIndex.Should().BeFalse();
        doc.Entries.Should().HaveCount(2);
        doc.Entries[0].Should().Be(new SitemapEntry("https://example.com/a", "2026-01-05", "daily", "0.8"));
        doc.Entries[1].Should().Be(new SitemapEntry("https://example.com/b", null, null, null));
    }

    [Fact]
    public void Parse_SitemapIndex_ReturnsChildReferences()
    {
        var xml = $"<sitemapindex {Ns}><sitemap><loc>https://example.com/s1.xml</loc><lastmod>2026-01-05</lastmod></sitemap><sitemap><loc>https://example.com/s2.xml</loc></sitemap></sitemapindex>";

        var doc = SitemapXmlParser.Parse(xml, 100);

        doc.IsIndex.Should().BeTrue();
        doc.Entries.Select(e => e.Loc).Should().Equal("https://example.com/s1.xml", "https://example.com/s2.xml");
    }

    [Fact]
    public void Parse_MalformedXml_ReportsPositionAndShortMessage_NotThePayload()
    {
        var xml = $"<urlset {Ns}>\n<url><loc>https://example.com/secret-path</loc></url>\n<url><loc>x</url>\n</urlset>";

        var doc = SitemapXmlParser.Parse(xml, 100);

        doc.Error.Should().NotBeNullOrEmpty();
        doc.ErrorLine.Should().Be(3);
        doc.Entries.Should().BeEmpty();
        doc.Error!.Length.Should().BeLessOrEqualTo(300);
    }

    [Fact]
    public void Parse_DocumentWithDtdAndExternalEntity_IsRejected()
    {
        var xml = "<?xml version=\"1.0\"?><!DOCTYPE urlset [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]>"
                  + $"<urlset {Ns}><url><loc>&xxe;</loc></url></urlset>";

        var doc = SitemapXmlParser.Parse(xml, 100);

        doc.Error.Should().NotBeNullOrEmpty();
        doc.Entries.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<html><body>Not found</body></html>")]
    public void Parse_EmptyOrNonSitemapDocument_IsAnError(string xml)
    {
        SitemapXmlParser.Parse(xml, 100).Error.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Parse_MoreEntriesThanTheCap_StopsAndFlagsTruncation()
    {
        var xml = $"<urlset {Ns}>" + string.Concat(Enumerable.Range(1, 5).Select(i => $"<url><loc>https://example.com/{i}</loc></url>")) + "</urlset>";

        var doc = SitemapXmlParser.Parse(xml, 3);

        doc.Entries.Should().HaveCount(3);
        doc.Truncated.Should().BeTrue();
        doc.Error.Should().BeNull();
    }

    [Fact]
    public void Parse_EmptyUrlSet_IsValidWithNoEntries()
    {
        var doc = SitemapXmlParser.Parse($"<urlset {Ns}></urlset>", 100);

        doc.Error.Should().BeNull();
        doc.Entries.Should().BeEmpty();
    }
}
