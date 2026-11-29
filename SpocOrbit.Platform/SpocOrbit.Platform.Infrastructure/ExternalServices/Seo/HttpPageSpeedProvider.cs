using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Application.Seo.Performance;
using SpocOrbit.Platform.Domain.Abstractions;
using SpocOrbit.Platform.Domain.Enum;
using SpocOrbit.Platform.Infrastructure.Common.Net;

namespace SpocOrbit.Platform.Infrastructure.ExternalServices.Seo;

/// <summary>
/// DG-ON-012.F1.1: single outbound seam to Google PageSpeed Insights (v5). One response carries Lighthouse lab data and CrUX field data, which are returned as separate lists.
/// The destination host is the configured provider endpoint (https only); the audited page URL is only a query value and is first checked with <see cref="SsrfGuard"/> so private
/// or internal addresses are never submitted. The API key travels in the <c>X-Goog-Api-Key</c> header (never in a URL or a log), the response size is capped by the client, and
/// the call never throws to the host: every failure is a <see cref="PerformanceProviderFailure"/>. Page-level CrUX field data is used when the page has it; otherwise the
/// origin-level (site-wide) CrUX data is returned flagged as <see cref="PagePerformanceResult.FieldIsOrigin"/> (stored under its own source, never as page data).
/// A metric the provider did not return is simply absent, never 0. Without an API key the provider reports "not configured" and nothing is fabricated.
/// </summary>
public sealed class HttpPageSpeedProvider : IPagePerformanceProvider
{
    public const string ProviderName = "PageSpeed Insights";

    // DG-ON-012: no INP entry. Lighthouse navigation runs (what PageSpeed Insights executes) have no user interaction and never emit an INP audit;
    // INP comes only from CrUX field data (FieldMetrics). Total Blocking Time is read instead as the lab proxy for INP.
    private static readonly (string AuditId, string Code)[] LabAudits =
    {
        ("largest-contentful-paint", PerformanceMetricCodes.Lcp),
        ("cumulative-layout-shift", PerformanceMetricCodes.Cls),
        ("first-contentful-paint", PerformanceMetricCodes.Fcp),
        ("server-response-time", PerformanceMetricCodes.Ttfb),
        ("speed-index", PerformanceMetricCodes.SpeedIndex),
        ("total-blocking-time", PerformanceMetricCodes.Tbt)
    };

    private static readonly (string Key, string Code, bool IsCls)[] FieldMetrics =
    {
        ("LARGEST_CONTENTFUL_PAINT_MS", PerformanceMetricCodes.Lcp, false),
        ("INTERACTION_TO_NEXT_PAINT", PerformanceMetricCodes.Inp, false),
        ("CUMULATIVE_LAYOUT_SHIFT_SCORE", PerformanceMetricCodes.Cls, true),
        ("FIRST_CONTENTFUL_PAINT_MS", PerformanceMetricCodes.Fcp, false),
        ("EXPERIMENTAL_TIME_TO_FIRST_BYTE", PerformanceMetricCodes.Ttfb, false)
    };

    private readonly HttpClient _client;
    private readonly PerformanceOptions _options;
    private readonly IClock _clock;
    private readonly ILogger<HttpPageSpeedProvider> _logger;

    public HttpPageSpeedProvider(HttpClient client, PerformanceOptions options, IClock clock, ILogger<HttpPageSpeedProvider> logger)
    {
        _client = client;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    public string Name => ProviderName;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey) && IsHttpsEndpoint(_options.BaseUrl);

    public async Task<PagePerformanceResult> MeasureAsync(string url, PerformanceDevice device, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        if (!IsConfigured) return PagePerformanceResult.Failed(PerformanceProviderFailure.Disabled, ProviderName, now);
        if (device is not (PerformanceDevice.Mobile or PerformanceDevice.Desktop) || !Uri.TryCreate(url, UriKind.Absolute, out var page) || page.Scheme is not ("http" or "https"))
            return PagePerformanceResult.Failed(PerformanceProviderFailure.InvalidUrl, ProviderName, now);

        try
        {
            await SsrfGuard.EnsurePublicHostAsync(page.Host, ct).ConfigureAwait(false);
        }
        catch (SsrfBlockedException)
        {
            _logger.LogWarning("Performance measurement skipped: the page host is not a public address");
            return PagePerformanceResult.Failed(PerformanceProviderFailure.InvalidUrl, ProviderName, now);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Performance measurement skipped: the page host could not be resolved");
            return PagePerformanceResult.Failed(PerformanceProviderFailure.InvalidUrl, ProviderName, now);
        }

        try
        {
            var strategy = device == PerformanceDevice.Mobile ? "mobile" : "desktop";
            var requestUri = $"{_options.BaseUrl}?url={Uri.EscapeDataString(page.AbsoluteUri)}&strategy={strategy}&category=performance";
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
            request.Headers.TryAddWithoutValidation("X-Goog-Api-Key", _options.ApiKey);

            using var response = await _client.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("Performance provider returned {Status}", (int)response.StatusCode);
                return PagePerformanceResult.Failed(PerformanceProviderFailure.RateLimited, ProviderName, now);
            }
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                _logger.LogWarning("Performance provider rejected the page request with {Status}", (int)response.StatusCode);
                return PagePerformanceResult.Failed(PerformanceProviderFailure.InvalidUrl, ProviderName, now);
            }
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Performance provider returned {Status}", (int)response.StatusCode);
                return PagePerformanceResult.Failed(PerformanceProviderFailure.Unavailable, ProviderName, now);
            }

            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            return Parse(body, now);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // shutdown, not a provider failure
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Performance provider call timed out");
            return PagePerformanceResult.Failed(PerformanceProviderFailure.Timeout, ProviderName, now);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning("Performance provider call failed: {Kind}", ex.GetType().Name);
            return PagePerformanceResult.Failed(PerformanceProviderFailure.Unavailable, ProviderName, now);
        }
    }

    /// <summary>Maps a PageSpeed Insights response. Public static so the mapping can be unit-tested without a network call.</summary>
    public static PagePerformanceResult Parse(string json, DateTimeOffset fallbackNow)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var lighthouse = Obj(root, "lighthouseResult");

        decimal? score = null;
        if (lighthouse is { } lh && Obj(Obj(lh, "categories"), "performance") is { } perf && Num(perf, "score") is { } s) score = Math.Round(s * 100m, 0);

        var lab = new List<ProviderMetric>();
        var diagnostics = new List<ProviderDiagnostic>();
        string? version = null, conditions = null;
        var measuredAt = fallbackNow;

        if (lighthouse is { } lhr)
        {
            version = Str(lhr, "lighthouseVersion") is { } v ? Cap($"Lighthouse {v}", 50) : null; // source_version is NVARCHAR(50)
            if (Str(lhr, "fetchTime") is { } ft && DateTimeOffset.TryParse(ft, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var fetched)) measuredAt = fetched;
            if (Obj(lhr, "configSettings") is { } cfg)
                conditions = Cap($"formFactor={Str(cfg, "formFactor")}; throttlingMethod={Str(cfg, "throttlingMethod")}; locale={Str(cfg, "locale")}", 1000);

            var audits = Obj(lhr, "audits");
            if (audits is { } a)
            {
                foreach (var (auditId, code) in LabAudits)
                {
                    if (Obj(a, auditId) is { } audit && Num(audit, "numericValue") is { } value) lab.Add(new ProviderMetric(code, Math.Round(value, 4), PerformanceClassifier.MetricUnit(code), null));
                }
                foreach (var rule in PerformanceRuleCatalog.Rules)
                {
                    if (Obj(a, rule.AuditId) is not { } audit) continue;
                    var details = Obj(audit, "details");
                    var savingsMs = details is { } d ? Num(d, "overallSavingsMs") : null;
                    var savingsBytes = details is { } d2 ? Num(d2, "overallSavingsBytes") : null;
                    diagnostics.Add(new ProviderDiagnostic(rule.AuditId, Cap(Str(audit, "title") ?? rule.Name, 200), Str(audit, "displayValue") is { } dv ? Cap(dv, 200) : null, Num(audit, "score"), savingsMs, savingsBytes));
                }
            }
        }

        // Page-level field data first. When the page has none (no loadingExperience metrics, or PageSpeed marked them origin_fallback), the origin-level data from
        // originLoadingExperience is used instead and flagged, so it is stored as site-wide data and never presented as this page's measurement. Never mixed per metric.
        var loading = Obj(root, "loadingExperience");
        var originFallback = loading is { } le && le.TryGetProperty("origin_fallback", out var of) && of.ValueKind == JsonValueKind.True;
        var field = originFallback ? new List<ProviderMetric>() : ReadField(loading);
        var fieldIsOrigin = false;
        if (field.Count == 0)
        {
            field = ReadField(Obj(root, "originLoadingExperience"));
            fieldIsOrigin = field.Count > 0;
        }

        return new PagePerformanceResult(PerformanceProviderFailure.None, ProviderName, version, measuredAt, conditions, score, lab, field, diagnostics, fieldIsOrigin);
    }

    /// <summary>CrUX metrics of one loading-experience object; only metrics with a percentile are listed.</summary>
    private static List<ProviderMetric> ReadField(JsonElement? experience)
    {
        var field = new List<ProviderMetric>();
        if (Obj(experience, "metrics") is not { } metrics) return field;
        foreach (var (key, code, isCls) in FieldMetrics)
        {
            if (Obj(metrics, key) is not { } m || Num(m, "percentile") is not { } p) continue;
            var value = isCls ? p / 100m : p; // CrUX reports CLS as a percentile multiplied by 100
            field.Add(new ProviderMetric(code, Math.Round(value, 4), PerformanceClassifier.MetricUnit(code), Str(m, "category")));
        }
        return field;
    }

    private static bool IsHttpsEndpoint(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;

    private static string Cap(string value, int max) => value.Length <= max ? value : value[..max];

    private static JsonElement? Obj(JsonElement? parent, string name) =>
        parent is { ValueKind: JsonValueKind.Object } p && p.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Object ? e : null;

    private static string? Str(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static decimal? Num(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetDecimal(out var d) ? d : null;
}
