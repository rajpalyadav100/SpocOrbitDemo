using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.Common.Net;

namespace SpocOrbit.Platform.Infrastructure.Common.Rendering;

/// <summary>Chooses the page fetcher for a website's render mode.</summary>
public sealed class PageFetcherResolver : IPageFetcherResolver
{
    private readonly SafeHttpPageFetcher _http;
    private readonly PlaywrightPageFetcher _render;
    private readonly CrawlerOptions _options;

    public PageFetcherResolver(SafeHttpPageFetcher http, PlaywrightPageFetcher render, CrawlerOptions options)
    {
        _http = http;
        _render = render;
        _options = options;
    }

    public IPageFetcher Resolve(WebsiteRenderMode mode)
    {
        // Use the browser only when the site opted in AND rendering is available on this host;
        // otherwise fall back to the fast HTTP fetcher so the site is still crawled.
        if (mode == WebsiteRenderMode.JavaScript && _options.RenderEnabled)
        {
            return _render;
        }
        return _http;
    }
}
