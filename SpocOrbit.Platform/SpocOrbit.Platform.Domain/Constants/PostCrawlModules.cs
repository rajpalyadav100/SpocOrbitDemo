namespace SpocOrbit.Platform.Domain.Constants;

/// <summary>
/// DG-ON-XXX: the On-Page analyses that can run automatically after a crawl completes. Codes are persisted (configuration JSON,
/// post-crawl run JSON) and sent over the API, so they never change. <see cref="All"/> is the run order: Recommendations is last
/// because it is generated from the other analyses' findings.
/// </summary>
public static class PostCrawlModules
{
    public const string TechnicalSeo = "TechnicalSeo";
    public const string Metadata = "Metadata";
    public const string ContentQuality = "ContentQuality";
    public const string LinksImages = "LinksImages";
    public const string Sitemaps = "Sitemaps";
    public const string StructuredData = "StructuredData";
    public const string PagePerformance = "PagePerformance";
    public const string Recommendations = "Recommendations";

    /// <summary>Every module, in run order.</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        TechnicalSeo, Metadata, ContentQuality, LinksImages, Sitemaps, StructuredData, PagePerformance, Recommendations
    };

    /// <summary>Used when a website has not chosen: everything except Page Performance (slow, and metered by the plan).</summary>
    public static readonly IReadOnlyList<string> Defaults = All.Where(m => m != PagePerformance).ToArray();

    /// <summary>The canonical code for <paramref name="value"/> (case-insensitive), or null when it is not a module.</summary>
    public static string? Find(string? value) =>
        All.FirstOrDefault(m => string.Equals(m, value?.Trim(), StringComparison.OrdinalIgnoreCase));

    // ---- GAP-38: which module owns a finding's rule code ----

    /// <summary>
    /// GAP-38: the rule-code prefixes of the <c>seo_findings</c> each module writes (the same prefixes as the modules' On-Page rule-status
    /// queries). PagePerformance and Recommendations write no such findings, so they own no prefix.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> RulePrefixes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        [TechnicalSeo] = new[] { "TECH-" },
        [Metadata] = new[] { "META-", "HEAD-" },
        [ContentQuality] = new[] { "CONTENT-" },
        [LinksImages] = new[] { "LINK-", "IMG-" },
        [Sitemaps] = new[] { "SM-" },
        [StructuredData] = new[] { "SD-" }
    };

    /// <summary>
    /// GAP-38: true when <paramref name="ruleCode"/> belongs to a module that is not in <paramref name="finishedModules"/> (failed, still
    /// running, skipped or not selected). Such an issue's absence says nothing about whether it was fixed, so it must keep its state.
    /// Rule codes no module owns (crawl-time rules) are never held.
    /// </summary>
    public static bool IsHeld(string? ruleCode, IReadOnlySet<string> finishedModules)
    {
        if (string.IsNullOrEmpty(ruleCode))
        {
            return false;
        }

        foreach (var (module, prefixes) in RulePrefixes)
        {
            if (!finishedModules.Contains(module) && prefixes.Any(p => ruleCode.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }
        return false;
    }

    // ---- DG-ON-017: auto-run module registry (metadata for the Settings page) ----

    /// <summary>DG-ON-017: shown on the Settings page but never selectable (no automatic crawl step exists; run from its own tab).</summary>
    public const string KeywordMapping = "KeywordMapping";

    /// <summary>DG-ON-017: shown on the Settings page as always on (snapshot, comparison and notifications run after every crawl).</summary>
    public const string AuditMonitoring = "AuditMonitoring";

    private static readonly string[] Analyses = { Metadata, ContentQuality, LinksImages, Sitemaps, StructuredData };

    /// <summary>
    /// DG-ON-017: the authoritative registry behind the Settings page, in display/run order. Only <see cref="All"/> codes are
    /// selectable; supporting pages (Overview, Crawl &amp; Discovery, Page Facts, Reports, Website Changes) are not modules and are
    /// never listed. <c>FeatureCode</c> is the plan feature the module's own service enforces (null = not plan-gated).
    /// </summary>
    public static readonly IReadOnlyList<AutoRunModuleDescriptor> Registry = new[]
    {
        new AutoRunModuleDescriptor(TechnicalSeo, "Technical SEO & Indexability",
            "Checks crawlability, indexability, canonical, redirects, robots, etc.", 1, true, false, false, Array.Empty<string>(), null, true, null),
        new AutoRunModuleDescriptor(Metadata, "Metadata & Headings",
            "Checks title, meta description, and heading (H1-H6) structure and quality.", 2, true, false, true, Array.Empty<string>(), null, true, null),
        new AutoRunModuleDescriptor(ContentQuality, "Content Quality",
            "Evaluates content depth, readability, duplication and other quality signals.", 3, true, false, true, Array.Empty<string>(), null, true, null),
        new AutoRunModuleDescriptor(LinksImages, "Links & Images",
            "Analyzes internal/external links, broken links and image SEO.", 4, true, false, true, Array.Empty<string>(), null, true, null),
        new AutoRunModuleDescriptor(Sitemaps, "Sitemaps",
            "Validates XML sitemaps, URLs and sitemap consistency.", 5, true, false, false, Array.Empty<string>(), null, true, null),
        new AutoRunModuleDescriptor(StructuredData, "Structured Data",
            "Validates structured data (Schema.org) implementation and coverage.", 6, true, false, true, Array.Empty<string>(), null, true, null),
        new AutoRunModuleDescriptor(PagePerformance, "Page Performance",
            "Analyzes page speed and core performance metrics (Core Web Vitals).", 7, true, false, false, Array.Empty<string>(),
            FeatureCodes.OnPagePerformancePages, false, null),
        new AutoRunModuleDescriptor(Recommendations, "Recommendations",
            "Generates prioritized, actionable SEO recommendations.", 8, true, false, false, Analyses, null, true, null),
        new AutoRunModuleDescriptor(KeywordMapping, "Keyword Mapping",
            "Checks target keyword usage, page mapping and relevance.", 9, false, false, false, Array.Empty<string>(), null, false,
            "Keyword mappings are maintained from the Keyword Mapping tab; there is no automatic crawl step."),
        new AutoRunModuleDescriptor(AuditMonitoring, "Audit Monitoring",
            "Tracks audit runs, issue trends and changes over time.", 10, false, true, false, Array.Empty<string>(), null, true,
            "Runs automatically after every completed crawl.")
    };
}

/// <summary>
/// DG-ON-017: metadata of one auto-run module. <c>Selectable</c> = can be chosen on the Settings page (a <see cref="PostCrawlModules.All"/>
/// code); <c>AlwaysOn</c> = runs after every crawl regardless of the selection; <c>DependsOn</c> = modules whose runs must finish first.
/// Every module requires a completed crawl.
/// </summary>
public sealed record AutoRunModuleDescriptor(
    string Code,
    string Name,
    string Description,
    int Order,
    bool Selectable,
    bool AlwaysOn,
    bool RequiresPageFacts,
    IReadOnlyList<string> DependsOn,
    string? FeatureCode,
    bool DefaultEnabled,
    string? UnavailableReason);
