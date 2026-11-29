using System.Text.Json;
using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Application.Ports.Out;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Performance;

/// <summary>One performance rule: a provider diagnostic (Lighthouse audit id) mapped to an issue and its recommendation template.</summary>
public sealed record PerformanceRuleDef(string Code, string AuditId, string Name, string? Metric, string Category, string Description, string Action, string Effort);

/// <summary>
/// DG-ON-012.F1.4/F1.5: versioned rule catalog. A rule fires only when the provider reported the matching diagnostic as failing (score below 0.9 or an estimated saving), so
/// every issue and recommendation carries provider evidence; nothing is guessed. Recommendation wording avoids promising score gains.
/// </summary>
public static class PerformanceRuleCatalog
{
    public const string Version = "1.0.0";
    public const string LcpCategory = "LCP optimization";
    public const string InpCategory = "INP optimization";
    public const string ClsCategory = "CLS optimization";
    public const string OtherCategory = "Other performance improvements";

    public static readonly IReadOnlyList<PerformanceRuleDef> Rules = new[]
    {
        new PerformanceRuleDef("PERF-001", "uses-optimized-images", "Images are not optimized", PerformanceMetricCodes.Lcp, LcpCategory,
            "Some images are larger than needed and slow down loading of the main content.", "Compress the listed images and re-export them at an appropriate quality level.", "Low"),
        new PerformanceRuleDef("PERF-002", "modern-image-formats", "Images are not served in a modern format", PerformanceMetricCodes.Lcp, LcpCategory,
            "Images use legacy formats where WebP or AVIF would be smaller.", "Convert the listed images to WebP or AVIF and serve them with a fallback where needed.", "Low"),
        new PerformanceRuleDef("PERF-003", "uses-responsive-images", "Images are larger than their display size", PerformanceMetricCodes.Lcp, LcpCategory,
            "Images are delivered at a larger size than they are displayed.", "Serve appropriately sized images with srcset and sizes.", "Medium"),
        new PerformanceRuleDef("PERF-004", "render-blocking-resources", "Render-blocking resources", PerformanceMetricCodes.Lcp, LcpCategory,
            "CSS or JavaScript in the head blocks the first render.", "Inline critical CSS, load the rest asynchronously and defer non-critical scripts.", "Medium"),
        new PerformanceRuleDef("PERF-005", "server-response-time", "Slow server response", PerformanceMetricCodes.Ttfb, LcpCategory,
            "The server takes long to answer the main document request.", "Improve server response time: caching, faster hosting or database and application tuning.", "High"),
        new PerformanceRuleDef("PERF-006", "prioritize-lcp-image", "Largest image is not preloaded", PerformanceMetricCodes.Lcp, LcpCategory,
            "The image that is painted last in the viewport is discovered late.", "Preload the main image (fetchpriority high) and avoid lazy-loading it.", "Low"),
        new PerformanceRuleDef("PERF-007", "unused-css-rules", "Unused CSS", PerformanceMetricCodes.Lcp, OtherCategory,
            "Stylesheets contain rules that this page does not use.", "Remove unused CSS or split it per page or template.", "Medium"),
        new PerformanceRuleDef("PERF-008", "unused-javascript", "Unused JavaScript", PerformanceMetricCodes.Inp, OtherCategory,
            "Scripts contain code that this page does not run.", "Remove unused JavaScript or split the bundle and load code on demand.", "Medium"),
        new PerformanceRuleDef("PERF-009", "bootup-time", "Excessive JavaScript execution time", PerformanceMetricCodes.Inp, InpCategory,
            "JavaScript takes a long time to parse, compile and run.", "Reduce JavaScript execution: ship less code and defer work that is not needed at load.", "High"),
        new PerformanceRuleDef("PERF-010", "long-tasks", "Long main-thread tasks", PerformanceMetricCodes.Inp, InpCategory,
            "Tasks block the main thread long enough to delay interactions.", "Break up long tasks, yield to the main thread and move heavy work off the main thread.", "High"),
        new PerformanceRuleDef("PERF-011", "third-party-summary", "Third-party scripts block the main thread", PerformanceMetricCodes.Inp, InpCategory,
            "Third-party code adds significant main-thread time.", "Remove unnecessary third-party scripts and load the rest asynchronously or after interaction.", "Medium"),
        new PerformanceRuleDef("PERF-012", "uses-long-cache-ttl", "Static assets have a poor cache policy", null, OtherCategory,
            "Static resources are not cached for long.", "Enable browser caching with long Cache-Control lifetimes for versioned static assets.", "Low"),
        new PerformanceRuleDef("PERF-013", "uses-text-compression", "Text resources are not compressed", PerformanceMetricCodes.Lcp, OtherCategory,
            "Text responses are sent without compression.", "Enable Brotli or gzip compression on the server or CDN.", "Low"),
        new PerformanceRuleDef("PERF-014", "total-byte-weight", "Large network payload", PerformanceMetricCodes.Lcp, OtherCategory,
            "The page transfers a large amount of data.", "Reduce payload size and consider serving static assets from a CDN.", "Medium"),
        new PerformanceRuleDef("PERF-015", "offscreen-images", "Offscreen images load immediately", PerformanceMetricCodes.Lcp, OtherCategory,
            "Images below the fold are loaded before they are needed.", "Lazy-load offscreen images and defer other non-critical resources.", "Low"),
        new PerformanceRuleDef("PERF-016", "unsized-images", "Images without explicit dimensions", PerformanceMetricCodes.Cls, ClsCategory,
            "Images and media without width and height shift the layout when they load.", "Set width and height (or aspect-ratio) on images and embeds, and reserve space for ads and embedded content.", "Low"),
        new PerformanceRuleDef("PERF-017", "layout-shifts", "Layout shifts", PerformanceMetricCodes.Cls, ClsCategory,
            "Elements move after they are first painted.", "Reserve space for dynamically injected content and avoid inserting content above existing content.", "Medium"),
        new PerformanceRuleDef("PERF-018", "font-display", "Web font loading causes shifts or delays", PerformanceMetricCodes.Cls, ClsCategory,
            "Fonts load late and change how text is rendered.", "Optimize font loading: font-display swap or optional, preload key fonts and use size-adjusted fallbacks.", "Low")
    };

    /// <summary>Rule for a provider diagnostic id, or null when the catalog does not cover it.</summary>
    public static PerformanceRuleDef? FindByAuditId(string auditId) => Rules.FirstOrDefault(r => string.Equals(r.AuditId, auditId, StringComparison.OrdinalIgnoreCase));

    public static PerformanceRuleDef? Find(string code) => Rules.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase));

    // Metric-level rules (a measured vital is not Good). They are detected issues; the diagnostics above carry the actionable recommendations.
    public const string LcpRule = "PERF-100";
    public const string InpRule = "PERF-101";
    public const string ClsRule = "PERF-102";

    private const string Source = "PageSpeed Insights";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Turns one provider measurement into issues. Provider diagnostics become issues only when the catalog covers them and they failed (score below 0.9) or carry an estimated
    /// saving; a saving makes the issue an "Opportunity" (estimate), otherwise it is "Detected". A Poor or NeedsImprovement LCP, INP or CLS adds a detected metric issue.
    /// Unique per audit, page, device and rule, so one measurement never yields the same issue twice. Pure.
    /// </summary>
    public static IReadOnlyList<PerformanceIssueInsert> Analyze(Guid auditId, Guid crawlPageId, string pageUrl, string device, PagePerformanceResult result, DateTimeOffset now)
    {
        var issues = new Dictionary<string, PerformanceIssueInsert>(StringComparer.Ordinal);

        foreach (var d in result.Diagnostics)
        {
            var rule = FindByAuditId(d.AuditId);
            if (rule is null || issues.ContainsKey(rule.Code)) continue;
            var hasSavings = d.SavingsMs is > 0 || d.SavingsBytes is > 0;
            if (!hasSavings && !(d.Score is < 0.9m)) continue;

            var severity = hasSavings ? SeverityFromSavings(d.SavingsMs) : d.Score is < 0.5m ? SeoSeverity.Error : SeoSeverity.Warning;
            var evidence = JsonSerializer.Serialize(new { source = Source, diagnostic = d.AuditId, title = d.Title, value = d.DisplayValue, score = d.Score, savingsMs = d.SavingsMs, savingsBytes = d.SavingsBytes }, Json);
            issues[rule.Code] = new PerformanceIssueInsert(auditId, crawlPageId, pageUrl, device, rule.Code, Version, rule.Name, hasSavings ? "Opportunity" : "Detected", rule.Metric,
                severity.ToString(), evidence, Source, d.SavingsMs, d.SavingsBytes, now);
        }

        // A Lab and a Field breach of the same vital are separate issues (never merged): the rule code carries the measurement type (e.g. PERF-100-L / PERF-100-F).
        AddMetricIssues(result.LabMetrics, nameof(PerformanceMeasurementType.Lab));
        // Origin-level (site-wide) field data is not this page's measurement, so it never raises a page issue.
        if (!result.FieldIsOrigin) AddMetricIssues(result.FieldMetrics, nameof(PerformanceMeasurementType.Field));
        return issues.Values.ToList();

        void AddMetricIssues(IReadOnlyList<ProviderMetric> metrics, string measurement)
        {
            foreach (var m in metrics)
            {
                var rating = PerformanceClassifier.Classify(m.Code, m.Value);
                if (rating is null or PerformanceRating.Good) continue;
                var (code, name) = m.Code switch
                {
                    PerformanceMetricCodes.Lcp => (LcpRule, "Largest Contentful Paint is slow"),
                    PerformanceMetricCodes.Inp => (InpRule, "Interaction to Next Paint is slow"),
                    _ => (ClsRule, "Cumulative Layout Shift is high")
                };
                var ruleCode = $"{code}-{measurement[0]}";
                if (issues.ContainsKey(ruleCode)) continue;
                var evidence = JsonSerializer.Serialize(new { source = Source, measurementType = measurement, metric = m.Code, value = m.Value, unit = PerformanceClassifier.MetricUnit(m.Code), rating = rating.ToString() }, Json);
                issues[ruleCode] = new PerformanceIssueInsert(auditId, crawlPageId, pageUrl, device, ruleCode, Version, $"{name} ({measurement})", "Detected", m.Code,
                    (rating == PerformanceRating.Poor ? SeoSeverity.Error : SeoSeverity.Warning).ToString(), evidence, Source, null, null, now);
            }
        }
    }

    /// <summary>Recommendation priority for an issue severity.</summary>
    public static string PriorityFor(string severity) => severity switch { nameof(SeoSeverity.Error) => "High", nameof(SeoSeverity.Warning) => "Medium", _ => "Low" };

    private static SeoSeverity SeverityFromSavings(decimal? savingsMs) => savingsMs switch
    {
        >= 1000m => SeoSeverity.Error,
        >= 300m => SeoSeverity.Warning,
        _ => SeoSeverity.Info
    };
}
