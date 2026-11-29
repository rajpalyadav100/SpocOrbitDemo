using SpocOrbit.Platform.Application.Ports.Out;

namespace SpocOrbit.Platform.Infrastructure.Common.Rendering;

/// <summary>DG-ON-014: PDF output for On-Page reports, reusing the shared Playwright browser (no second browser, no new dependency).</summary>
public sealed class PlaywrightReportPdfRenderer : IReportPdfRenderer
{
    private readonly IBrowserPageRenderer _browser;
    public PlaywrightReportPdfRenderer(IBrowserPageRenderer browser) => _browser = browser;

    public Task<byte[]> RenderAsync(string html, CancellationToken ct = default) => _browser.RenderPdfAsync(html, ct);
}
