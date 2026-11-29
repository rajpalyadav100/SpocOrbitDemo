using SpocOrbit.Platform.Infrastructure.Common.Verification;
using FluentAssertions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public sealed class HtmlMetaExtractTests
{
    [Fact]
    public void Extract_FindsMatchingMetaContent_AnyAttributeOrder()
    {
        var html = "<html><head>" +
                   "<meta charset=\"utf-8\">" +
                   "<meta content=\"tok-123\" name=\"spocorbit-site-verification\">" +
                   "<meta name=\"other\" content=\"nope\">" +
                   "</head></html>";
        var found = HtmlMetaWebsiteVerifier.ExtractMetaContents(html, "spocorbit-site-verification");
        found.Should().ContainSingle().Which.Should().Be("tok-123");
    }

    [Fact]
    public void Extract_NoMatch_ReturnsEmpty()
    {
        var found = HtmlMetaWebsiteVerifier.ExtractMetaContents("<html></html>", "spocorbit-site-verification");
        found.Should().BeEmpty();
    }
}
