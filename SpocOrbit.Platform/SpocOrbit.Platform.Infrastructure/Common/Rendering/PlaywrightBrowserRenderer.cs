using System.Reflection;
using SpocOrbit.Platform.Application.Accessibility;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Accessibility;
using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Application.Ports.Out;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;

namespace SpocOrbit.Platform.Infrastructure.Common.Rendering;

/// <summary>
/// Real Playwright renderer (DG-CRAWL-004). A single shared, lazily-launched Chromium instance; a
/// fresh isolated context+page per render (disposed immediately). Concurrency is bounded to protect
/// memory, and the browser self-heals: if it dies, the next render relaunches it. Implements
/// <see cref="IAsyncDisposable"/> so the host disposes browser resources on shutdown.
/// </summary>
public sealed class PlaywrightBrowserRenderer : IBrowserPageRenderer, IAsyncDisposable
{
    private readonly CrawlerOptions _options;
    private readonly ILogger<PlaywrightBrowserRenderer> _logger;
    private readonly SemaphoreSlim _concurrency;
    private readonly SemaphoreSlim _launchLock = new(1, 1);

    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public PlaywrightBrowserRenderer(CrawlerOptions options, ILogger<PlaywrightBrowserRenderer> logger)
    {
        _options = options;
        _logger = logger;
        _concurrency = new SemaphoreSlim(Math.Max(1, options.RenderConcurrency));
    }

    public async Task<RenderedResult> RenderAsync(string url, CancellationToken ct = default)
    {
        await _concurrency.WaitAsync(ct);
        try
        {
            var browser = await GetBrowserAsync(ct);
            await using var context = await NewGuardedContextAsync(browser);
            var page = await context.NewPageAsync();

            var waitUntil = _options.RenderWaitUntil?.ToLowerInvariant() switch
            {
                "load" => WaitUntilState.Load,
                "domcontentloaded" => WaitUntilState.DOMContentLoaded,
                _ => WaitUntilState.NetworkIdle
            };

            var response = await page.GotoAsync(url, new PageGotoOptions
            {
                WaitUntil = waitUntil,
                Timeout = Math.Max(1000, _options.RenderTimeoutSeconds * 1000)
            });

            var html = await page.ContentAsync();

            // GAP-11: report where the navigation really ended so the crawler can deduplicate redirected pages. The chain lists each
            // redirect target in order (the original request excluded), the same shape as the HTTP fetcher's chain.
            var chain = new List<string>();
            for (var request = response?.Request; request?.RedirectedFrom is not null; request = request.RedirectedFrom)
            {
                chain.Add(request.Url);
            }
            chain.Reverse();

            return new RenderedResult(response?.Status, html, page.Url, chain.Count > 0 ? chain : null);
        }
        catch (Exception ex)
        {
            // A crashed/hung browser is discarded so the next call relaunches a clean one.
            _logger.LogWarning(ex, "Playwright render error for {Url}; recycling browser", url);
            await RecycleBrowserAsync();
            throw;
        }
        finally
        {
            _concurrency.Release();
        }
    }

    /// <summary>DG-A11Y-001: navigates to the page, injects axe-core, and returns axe.run() as JSON.
    /// Reuses the same shared browser, SSRF route guard and self-healing recycle logic as RenderAsync.</summary>
    public Task<string> RunAccessibilityScanAsync(string url, CancellationToken ct = default) =>
        RunAxeAsync(url, options: null, ct);

    /// <summary>BE-A11Y-001: same scan with explicit axe options. Known failures surface as
    /// <see cref="AccessibilityScanException"/> carrying an <c>A11Y_*</c> code.</summary>
    public Task<string> RunAccessibilityScanAsync(string url, AxeRunOptions options, CancellationToken ct = default) =>
        RunAxeAsync(url, options, ct);

    private async Task<string> RunAxeAsync(string url, AxeRunOptions? options, CancellationToken ct)
    {
        await _concurrency.WaitAsync(ct);
        try
        {
            var browser = await GetBrowserAsync(ct);
            await using var context = await NewGuardedContextAsync(browser);
            var page = await context.NewPageAsync();

            await page.GotoAsync(url, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = Math.Max(1000, _options.RenderTimeoutSeconds * 1000)
            });

            // axe comes from the embedded worker bundle only — never from a CDN or the page.
            await page.AddScriptTagAsync(new PageAddScriptTagOptions { Content = AxeScript.Value });

            if (options is not null && !string.IsNullOrEmpty(options.ExpectedVersion))
            {
                // A page that defines its own window.axe (or blocks ours) must not be trusted.
                var version = await page.EvaluateAsync<string?>(
                    "() => (typeof axe !== 'undefined' && axe && axe.version) ? String(axe.version) : null");
                if (!string.Equals(version, options.ExpectedVersion, StringComparison.Ordinal))
                    throw new AccessibilityScanException(A11yErrorCodes.InjectionFailed,
                        "axe-core was not injected at the pinned version.");
            }

            // axe.run() is async and returns the full results object; stringify in-page so we get
            // one JSON payload back rather than marshalling a deep object graph across the CDP boundary.
            var run = page.EvaluateAsync<string>(
                "async (opts) => JSON.stringify(await axe.run(document, opts))", BuildAxeRunArgs(options));

            try
            {
                return options is null ? await run : await run.WaitAsync(options.Timeout, ct);
            }
            catch (TimeoutException ex)
            {
                throw new AccessibilityScanException(A11yErrorCodes.Timeout, "axe did not finish in time.", ex);
            }
        }
        catch (PlaywrightException ex) when (IsPageCrash(ex))
        {
            _logger.LogWarning(ex, "Playwright page crashed during accessibility scan of {Url}; recycling browser", url);
            await RecycleBrowserAsync();
            throw new AccessibilityScanException(A11yErrorCodes.PageCrashed, "The page or browser crashed during the scan.", ex);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Playwright accessibility scan error for {Url}; recycling browser", url);
            await RecycleBrowserAsync();
            throw;
        }
        finally
        {
            _concurrency.Release();
        }
    }

    /// <summary>DG-ON-014: prints generated report HTML to PDF. Uses an isolated context with JavaScript off and every request aborted, so the document
    /// can only render its own inline content (no outbound fetches).</summary>
    public async Task<byte[]> RenderPdfAsync(string html, CancellationToken ct = default)
    {
        await _concurrency.WaitAsync(ct);
        try
        {
            var browser = await GetBrowserAsync(ct);
            await using var context = await browser.NewContextAsync(new BrowserNewContextOptions { JavaScriptEnabled = false });
            await context.RouteAsync("**/*", async route => await route.AbortAsync());
            var page = await context.NewPageAsync();
            await page.SetContentAsync(html, new PageSetContentOptions { WaitUntil = WaitUntilState.Load });
            return await page.PdfAsync(new PagePdfOptions
            {
                Format = "A4",
                PrintBackground = true,
                // Consistent page formatting: a footer with the product name and "Page x of y" on every page.
                DisplayHeaderFooter = true,
                HeaderTemplate = "<div></div>",
                FooterTemplate = "<div style=\"width:100%;font-size:8px;color:#6b7280;padding:0 10mm;display:flex;justify-content:space-between;font-family:Arial,sans-serif\">" +
                                 "<span>SpocOrbit &mdash; On-Page SEO report</span><span>Page <span class=\"pageNumber\"></span> of <span class=\"totalPages\"></span></span></div>",
                Margin = new Margin { Top = "14mm", Bottom = "16mm", Left = "10mm", Right = "10mm" }
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Playwright PDF render error; recycling browser");
            await RecycleBrowserAsync();
            throw;
        }
        finally
        {
            _concurrency.Release();
        }
    }

    private static object BuildAxeRunArgs(AxeRunOptions? options)
    {
        var args = new Dictionary<string, object?>
        {
            ["resultTypes"] = options is null || options.IncludeIncomplete
                ? new[] { "violations", "incomplete" }
                : new[] { "violations" },
            // Cross-origin frames are not scanned (framesSkipped); no element refs / ancestry in the payload.
            ["iframes"] = false,
            ["elementRef"] = false,
            ["selectors"] = true,
            ["ancestry"] = false
        };

        if (options is null) return args;

        if (options.Tags.Count > 0)
            args["runOnly"] = new Dictionary<string, object?> { ["type"] = "tag", ["values"] = options.Tags.ToArray() };
        if (options.DisabledRuleIds.Count > 0)
            args["rules"] = options.DisabledRuleIds.ToDictionary(id => id, _ => (object?)new { enabled = false });

        return args;
    }

    private static bool IsPageCrash(PlaywrightException ex) =>
        ex.Message.Contains("crash", StringComparison.OrdinalIgnoreCase) ||
        ex.Message.Contains("Target closed", StringComparison.OrdinalIgnoreCase) ||
        ex.Message.Contains("has been closed", StringComparison.OrdinalIgnoreCase);

    /// <summary>Isolated context with the same defence-in-depth SSRF guard as RenderAsync: any
    /// sub-request (XHR, iframe, image) to a private/loopback address is aborted.</summary>
    private async Task<IBrowserContext> NewGuardedContextAsync(IBrowser browser)
    {
        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            JavaScriptEnabled = true,
            IgnoreHTTPSErrors = false,
            UserAgent = Compatibility.LegacyBrand.CrawlerUserAgent // BE-REN-001: new + old token
        });

        await context.RouteAsync("**/*", async route =>
        {
            if (Uri.TryCreate(route.Request.Url, UriKind.Absolute, out var reqUri) &&
                await IsBlockedHostAsync(reqUri.Host))
            {
                await route.AbortAsync();
            }
            else
            {
                await route.ContinueAsync();
            }
        });

        return context;
    }

    /// <summary>axe.min.js (vendored, MPL-2.0 — see ThirdParty/axe-core.LICENSE.txt), loaded once and
    /// cached: avoids re-reading the ~580KB embedded resource on every scan.</summary>
    private static readonly Lazy<string> AxeScript = new(() =>
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resourceName = "SpocOrbit.Platform.Infrastructure.ThirdParty.axe.min.js";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });

    private async Task<IBrowser> GetBrowserAsync(CancellationToken ct)
    {
        if (_browser is { IsConnected: true })
        {
            return _browser;
        }

        await _launchLock.WaitAsync(ct);
        try
        {
            if (_browser is { IsConnected: true })
            {
                return _browser;
            }

            _playwright ??= await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true,
                Args = new[] { "--no-sandbox", "--disable-dev-shm-usage" }
            });
            _logger.LogInformation("Playwright Chromium launched");
            return _browser;
        }
        finally
        {
            _launchLock.Release();
        }
    }

    private async Task RecycleBrowserAsync()
    {
        try
        {
            if (_browser is not null)
            {
                await _browser.DisposeAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error disposing crashed browser");
        }
        finally
        {
            _browser = null;
        }
    }

    /// <summary>
    /// DG-ON-002: a sub-request is blocked when its host is an internal name, or when ANY resolved address is private/unroutable
    /// (previously only the first address was judged, which a multi-record answer could abuse).
    /// </summary>
    private static async Task<bool> IsBlockedHostAsync(string host)
    {
        if (SpocOrbit.Platform.Application.Crawling.HostPolicy.IsForbiddenHostName(host))
        {
            return true;
        }
        if (System.Net.IPAddress.TryParse(host.Trim('[', ']'), out var literal))
        {
            return Net.SsrfGuard.IsPrivate(literal);
        }
        try
        {
            var addrs = await System.Net.Dns.GetHostAddressesAsync(host);
            return addrs.Length == 0 || addrs.Any(Net.SsrfGuard.IsPrivate);
        }
        catch
        {
            return true; // unresolvable: refuse
        }
    }

    public async ValueTask DisposeAsync()
    {
        await RecycleBrowserAsync();
        _playwright?.Dispose();
        _concurrency.Dispose();
        _launchLock.Dispose();
    }
}
