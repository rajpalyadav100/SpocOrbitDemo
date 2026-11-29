namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>How a website's pages are fetched during a crawl.</summary>
public enum WebsiteRenderMode
{
    /// <summary>Plain HTTP fetch (fast; no JavaScript execution).</summary>
    Http = 0,
    /// <summary>Headless-browser render (Playwright) for JavaScript-rendered pages.</summary>
    JavaScript = 1
}
