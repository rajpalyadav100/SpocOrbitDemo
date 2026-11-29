using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Infrastructure.Common.Rendering;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

/// <summary>
/// Unit tests for the DG-CRAWL-004 Playwright fetcher wrapper using a fake browser renderer
/// (no real browser). The actual Playwright rendering is covered by browser integration tests
/// that require a browser-capable container (see notes).
/// </summary>
public sealed class PlaywrightPageFetcherTests
{
    private static PlaywrightPageFetcher Build(IBrowserPageRenderer renderer, CrawlerOptions? opts = null)
        => new(renderer, opts ?? new CrawlerOptions { RenderTimeoutSeconds = 1, MaxResponseBytes = 1_048_576 },
               NullLogger<PlaywrightPageFetcher>.Instance);

    [Fact]
    public async Task Fetch_RendersDom_ReturnsHtml()
    {
        var fetcher = Build(new FakeRenderer((_, _) => Task.FromResult(new RenderedResult(200, "<html>rendered</html>"))));
        var page = await fetcher.FetchAsync("https://8.8.8.8/"); // public IP literal (no DNS)
        page.Error.Should().BeNull();
        page.StatusCode.Should().Be(200);
        page.Html.Should().Contain("rendered");
    }

    [Fact]
    public async Task Fetch_BrowserCrash_DoesNotThrow_ReturnsError()
    {
        var fetcher = Build(new FakeRenderer((_, _) => throw new InvalidOperationException("Target crashed")));
        var page = await fetcher.FetchAsync("https://8.8.8.8/");
        page.Error.Should().NotBeNull();          // surfaced as a page error…
        page.Html.Should().BeNull();              // …never thrown (worker survives browser failure)
    }

    [Fact]
    public async Task Fetch_PrivateHost_BlockedBySsrf()
    {
        var fetcher = Build(new FakeRenderer((_, _) => Task.FromResult(new RenderedResult(200, "<html/>"))));
        var page = await fetcher.FetchAsync("https://127.0.0.1/");
        page.Error.Should().NotBeNull();          // SSRF guard blocked it before rendering
        page.Html.Should().BeNull();
    }

    [Fact]
    public async Task Fetch_Timeout_ReturnsTimedOut()
    {
        var fetcher = Build(new FakeRenderer(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct); // exceeds the 1s render timeout
            return new RenderedResult(200, "late");
        }));
        var page = await fetcher.FetchAsync("https://8.8.8.8/");
        page.Error.Should().NotBeNull();
        page.Html.Should().BeNull();
    }

    [Fact]
    public async Task Fetch_LargeResponse_Truncated()
    {
        var big = new string('x', 5000);
        var fetcher = Build(
            new FakeRenderer((_, _) => Task.FromResult(new RenderedResult(200, big))),
            new CrawlerOptions { RenderTimeoutSeconds = 5, MaxResponseBytes = 4096 });
        var page = await fetcher.FetchAsync("https://8.8.8.8/");
        page.Html!.Length.Should().Be(4096); // capped
    }

    [Fact]
    public async Task Fetch_RenderedRedirect_ReturnsFinalUrlAndRedirectChain()
    {
        // GAP-11: the crawler deduplicates on FinalUrl, so a redirected rendered page must report where it landed.
        var fetcher = Build(new FakeRenderer((_, _) => Task.FromResult(
            new RenderedResult(200, "<html/>", "https://8.8.4.4/landing", new[] { "https://8.8.4.4/landing" }))));
        var page = await fetcher.FetchAsync("https://8.8.8.8/old");
        page.Error.Should().BeNull();
        page.FinalUrl.Should().Be("https://8.8.4.4/landing");
        page.RedirectChain.Should().Equal("https://8.8.4.4/landing");
    }

    [Fact]
    public async Task Fetch_RenderedRedirectToPrivateHost_IsBlocked()
    {
        var fetcher = Build(new FakeRenderer((_, _) => Task.FromResult(new RenderedResult(200, "<html/>", "https://10.0.0.5/admin"))));
        var page = await fetcher.FetchAsync("https://8.8.8.8/");
        page.ErrorKind.Should().Be(FetchErrorKind.Blocked);
        page.Html.Should().BeNull();
        page.FinalUrl.Should().Be("https://8.8.8.8/", "a blocked internal URL is never reported as the page's URL");
    }

    private sealed class FakeRenderer : IBrowserPageRenderer
    {
        private readonly Func<string, CancellationToken, Task<RenderedResult>> _fn;
        public FakeRenderer(Func<string, CancellationToken, Task<RenderedResult>> fn) => _fn = fn;
        public Task<RenderedResult> RenderAsync(string url, CancellationToken ct = default) => _fn(url, ct);
    }
}
