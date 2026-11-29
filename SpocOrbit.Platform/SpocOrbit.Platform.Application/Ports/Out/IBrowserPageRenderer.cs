using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Ports.Out;

/// <summary>
/// Thin abstraction over a headless browser (Playwright). Renders a URL and returns the rendered DOM.
/// May throw on navigation/timeout/browser failure — the caller (<c>PlaywrightPageFetcher</c>) maps
/// those into a safe <see cref="FetchedPage"/> so the crawl job survives browser failures.
/// </summary>
public interface IBrowserPageRenderer
{
    Task<RenderedResult> RenderAsync(string url, CancellationToken ct = default);

    /// <summary>Runs axe-core (DG-A11Y-001) against the live rendered DOM at <paramref name="url"/> and
    /// returns the raw axe.run() result as JSON. Unlike <see cref="RenderAsync"/>, this needs a live
    /// browser page (script injection + evaluation), not just the rendered HTML — so it's only
    /// supported by a real Playwright renderer. Existing test fakes for <see cref="RenderAsync"/> don't
    /// need to implement this (default throws) unless the test specifically exercises accessibility scanning.</summary>
    Task<string> RunAccessibilityScanAsync(string url, CancellationToken ct = default) =>
        throw new NotSupportedException("This renderer does not support accessibility scanning.");

    /// <summary>BE-A11Y-001: same scan with explicit axe options (tags, disabled rules, timeout, expected
    /// version). Throws <see cref="SpocOrbit.Platform.Application.Accessibility.AccessibilityScanException"/>
    /// with an <c>A11Y_*</c> code for known failures. Defaults to the option-less overload so existing
    /// renderers and test fakes keep working.</summary>
    Task<string> RunAccessibilityScanAsync(string url, SpocOrbit.Platform.Application.Models.Accessibility.AxeRunOptions options,
        CancellationToken ct = default) => RunAccessibilityScanAsync(url, ct);

    /// <summary>DG-ON-014: prints a self-contained HTML document (no network access, JavaScript off) to PDF. Defaults to unsupported so existing renderers and test fakes keep working.</summary>
    Task<byte[]> RenderPdfAsync(string html, CancellationToken ct = default) =>
        throw new NotSupportedException("This renderer does not support PDF output.");
}
