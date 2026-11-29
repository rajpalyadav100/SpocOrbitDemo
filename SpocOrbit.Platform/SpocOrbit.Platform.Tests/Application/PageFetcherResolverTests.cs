using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.Common.Net;
using SpocOrbit.Platform.Infrastructure.Common.Rendering;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SpocOrbit.Platform.Tests.Application;

public sealed class PageFetcherResolverTests
{
    private static (PageFetcherResolver resolver, SafeHttpPageFetcher http, PlaywrightPageFetcher render) Build(bool renderEnabled)
    {
        var opts = new CrawlerOptions { RenderEnabled = renderEnabled };
        var http = new SafeHttpPageFetcher(new HttpClient(), opts, NullLogger<SafeHttpPageFetcher>.Instance);
        var render = new PlaywrightPageFetcher(new NoopRenderer(), opts, NullLogger<PlaywrightPageFetcher>.Instance);
        return (new PageFetcherResolver(http, render, opts), http, render);
    }

    [Fact]
    public void Resolve_JavaScript_WhenRenderEnabled_UsesPlaywright()
    {
        var (resolver, _, render) = Build(renderEnabled: true);
        resolver.Resolve(WebsiteRenderMode.JavaScript).Should().BeSameAs(render);
    }

    [Fact]
    public void Resolve_JavaScript_WhenRenderDisabled_FallsBackToHttp()
    {
        var (resolver, http, _) = Build(renderEnabled: false);
        resolver.Resolve(WebsiteRenderMode.JavaScript).Should().BeSameAs(http);
    }

    [Fact]
    public void Resolve_Http_AlwaysUsesHttp()
    {
        var (resolver, http, _) = Build(renderEnabled: true);
        resolver.Resolve(WebsiteRenderMode.Http).Should().BeSameAs(http);
    }

    private sealed class NoopRenderer : IBrowserPageRenderer
    {
        public Task<RenderedResult> RenderAsync(string url, CancellationToken ct = default)
            => Task.FromResult(new RenderedResult(200, "<html/>"));
    }
}
