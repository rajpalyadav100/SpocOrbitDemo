using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>Selects the page fetcher for a website's render mode (HTTP vs JavaScript/Playwright).</summary>
public interface IPageFetcherResolver
{
    IPageFetcher Resolve(WebsiteRenderMode mode);
}
