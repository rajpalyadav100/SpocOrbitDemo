using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Infrastructure.Common.Net;
using FluentAssertions;
using System.Net;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public sealed class CrawlerHelpersTests
{
    // ---- URL normalization ----
    [Theory]
    [InlineData("https://Example.com/", null, "https://example.com/")]
    [InlineData("https://example.com/a/", null, "https://example.com/a")]
    [InlineData("https://example.com:443/x", null, "https://example.com/x")]
    [InlineData("https://example.com/x#frag", null, "https://example.com/x")]
    public void Normalize_Canonicalises(string raw, string? _, string expected)
        => UrlNormalizer.Normalize(raw).Should().Be(expected);

    [Fact]
    public void Normalize_ResolvesRelative()
    {
        var b = new Uri("https://example.com/dir/page");
        UrlNormalizer.Normalize("../other", b).Should().Be("https://example.com/other");
    }

    [Theory]
    [InlineData("mailto:a@b.com")]
    [InlineData("javascript:void(0)")]
    [InlineData("ftp://example.com")]
    public void Normalize_RejectsNonHttp(string raw)
        => UrlNormalizer.Normalize(raw).Should().BeNull();

    [Fact]
    public void IsSameSite_HandlesSubdomains()
    {
        var site = new Uri("https://example.com");
        UrlNormalizer.IsSameSite(site, new Uri("https://example.com/x"), false).Should().BeTrue();
        UrlNormalizer.IsSameSite(site, new Uri("https://blog.example.com"), true).Should().BeTrue();
        UrlNormalizer.IsSameSite(site, new Uri("https://blog.example.com"), false).Should().BeFalse();
        UrlNormalizer.IsSameSite(site, new Uri("https://evil.com"), true).Should().BeFalse();
    }

    // ---- internal-link extraction ----
    [Fact]
    public void ExtractInternalLinks_KeepsSameSite_DropsExternalAndAnchors()
    {
        var html = """
            <a href="/about">About</a>
            <a href="https://example.com/team">Team</a>
            <a href="https://other.com/x">External</a>
            <a href="#top">Anchor</a>
            <a href="mailto:a@b.com">Mail</a>
            """;
        var links = HtmlAnalyzer.ExtractInternalLinks(html, new Uri("https://example.com"), allowSubdomains: false);
        links.Should().BeEquivalentTo(new[] { "https://example.com/about", "https://example.com/team" });
    }

    [Fact]
    public void ExtractTitle_And_Hash()
    {
        HtmlAnalyzer.ExtractTitle("<title>Hello &amp; Hi</title>").Should().Be("Hello & Hi");
        HtmlAnalyzer.ContentHash("abc").Should().Be(HtmlAnalyzer.ContentHash("abc"));
        HtmlAnalyzer.ContentHash("abc").Should().NotBe(HtmlAnalyzer.ContentHash("abd"));
    }

    // ---- SSRF classification ----
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("10.0.0.5", true)]
    [InlineData("172.16.3.4", true)]
    [InlineData("192.168.1.1", true)]
    [InlineData("169.254.1.1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("1.1.1.1", false)]
    public void SsrfGuard_ClassifiesPrivate(string ip, bool expectedPrivate)
        => SsrfGuard.IsPrivate(IPAddress.Parse(ip)).Should().Be(expectedPrivate);

    [Fact]
    public async Task SsrfGuard_BlocksLoopbackHost()
    {
        await FluentActions.Invoking(() => SsrfGuard.EnsurePublicHostAsync("127.0.0.1", default))
            .Should().ThrowAsync<InvalidOperationException>();
    }
}
