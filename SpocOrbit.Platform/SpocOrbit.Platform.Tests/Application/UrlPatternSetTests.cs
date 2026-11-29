using FluentAssertions;
using SpocOrbit.Platform.Application.Crawling;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>DG-ON-017: crawler include/exclude patterns (kept from the removed Off-Page discovery tests, OFF-REMOVE-001).</summary>
public sealed class UrlPatternSetTests
{
    [Fact]
    public void GlobAndSubstringPatterns_Match()
    {
        var set = new UrlPatternSet(new[] { "*/admin/*", "login" });

        set.IsMatch("https://example.com/admin/users").Should().BeTrue();
        set.IsMatch("https://example.com/Login?next=/").Should().BeTrue();
        set.IsMatch("https://example.com/blog/post").Should().BeFalse();
    }

    [Fact]
    public void NoPatterns_IsEmpty_AndMatchesNothing()
    {
        var set = new UrlPatternSet(Array.Empty<string>());

        set.IsEmpty.Should().BeTrue();
        set.IsMatch("https://example.com/").Should().BeFalse();
    }
}
