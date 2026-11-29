using System.Text.Json;
using SpocOrbit.Platform.Domain.Crawling;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Technical;

// DG-ON-004: pure, I/O-free inputs and contracts of the Technical SEO rule engine. These types deliberately do NOT implement
// the crawl-time IRule (those are auto-registered by assembly scan and run during the crawl).

public sealed record TechnicalHeading(int Level, string Text);

public sealed record TechnicalImage(string? Url, bool AltMissing);

public sealed record TechnicalLink(string Url, bool Internal);

/// <summary>GAP-08: one <c>&lt;link rel="alternate" hreflang&gt;</c> annotation; <see cref="Url"/> is normalized like the page URL.</summary>
public sealed record TechnicalHreflang(string Code, string Url);

/// <summary>One crawled URL with its normalized facts. URLs are normalized with <c>UrlNormalizer.Normalize</c>.
/// <see cref="HasFacts"/> is true only when extraction Completed; skipped/failed/unextracted pages have no facts.</summary>
public sealed class TechnicalPage
{
    public Guid CrawlPageId { get; init; }
    public string Url { get; init; } = string.Empty;
    public string? FinalUrl { get; init; }
    public int CrawlStatus { get; init; }
    public int? StatusCode { get; init; }
    public string? ContentType { get; init; }
    public long? ContentLength { get; init; }
    public string? SkippedReason { get; init; }
    public IReadOnlyList<string> RedirectChain { get; init; } = Array.Empty<string>();
    public string ExtractionStatus { get; init; } = "None";
    public bool HasFacts { get; init; }
    public string? Title { get; init; }
    public string? MetaDescription { get; init; }
    public string? CanonicalUrl { get; init; }
    public string? RobotsMeta { get; init; }
    public string? XRobotsTag { get; init; }
    public IReadOnlyList<TechnicalHeading> Headings { get; init; } = Array.Empty<TechnicalHeading>();
    public IReadOnlyList<TechnicalImage> Images { get; init; } = Array.Empty<TechnicalImage>();
    public IReadOnlyList<TechnicalLink> Links { get; init; } = Array.Empty<TechnicalLink>();
    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();

    /// <summary>GAP-08: hreflang annotations of the page (TECH-011).</summary>
    public IReadOnlyList<TechnicalHreflang> Hreflang { get; init; } = Array.Empty<TechnicalHreflang>();

    /// <summary>GAP-08: http:// resources the page loads (TECH-013). Null when the facts predate extractor 1.3.0 and did not record them.</summary>
    public IReadOnlyList<string>? InsecureResources { get; init; }

    /// <summary>GAP-35: how the crawler found the URL (<see cref="CrawlDiscoverySource"/>); null for rows crawled before V026.</summary>
    public string? DiscoverySource { get; init; }

    /// <summary>GAP-35: true for the crawl's start page, the root of the TECH-014 click-depth walk.</summary>
    public bool IsHomepage => string.Equals(DiscoverySource, CrawlDiscoverySource.Homepage, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the requested URL did not end at itself (redirect chain, or a different final URL).</summary>
    public bool IsRedirected => RedirectChain.Count > 0 || (FinalUrl is not null && !string.Equals(FinalUrl, Url, StringComparison.Ordinal));

    /// <summary>True when the crawler skipped the URL because robots.txt disallowed it (a crawl restriction, not a page directive).</summary>
    public bool IsBlockedByRobotsTxt => SkippedReason is not null && SkippedReason.Contains("robots.txt", StringComparison.OrdinalIgnoreCase);

    /// <summary>The page the facts describe: not redirected and extracted. Redirect sources are covered by the redirect rule.</summary>
    public bool IsAnalyzable => HasFacts && !IsRedirected;
}

/// <summary>Everything one evaluation needs. Built once per audit; rules read it and never mutate it.</summary>
public sealed class TechnicalAuditContext
{
    public TechnicalAuditContext(IReadOnlyList<TechnicalPage> pages)
    {
        Pages = pages;
        Analyzable = pages.Where(p => p.IsAnalyzable).ToList();
        var byUrl = new Dictionary<string, TechnicalPage>(StringComparer.Ordinal);
        foreach (var p in pages)
        {
            byUrl.TryAdd(p.Url, p);
        }
        foreach (var p in pages.Where(p => p.FinalUrl is not null))
        {
            byUrl.TryAdd(p.FinalUrl!, p);
        }
        ByUrl = byUrl;
    }

    public IReadOnlyList<TechnicalPage> Pages { get; }
    public IReadOnlyList<TechnicalPage> Analyzable { get; }
    public IReadOnlyDictionary<string, TechnicalPage> ByUrl { get; }
}

/// <summary>A rule hit for one URL. Metadata (name, category, severity, version, recommendation) comes from the rule definition.</summary>
public sealed record TechnicalFinding(string Url, string Evidence);

/// <summary>Effective rule: global definition + organization override. <see cref="Severity"/> already reflects the override.</summary>
public sealed record TechnicalRuleDefinition(string RuleCode, string RuleName, string Category, SeoSeverity Severity, string RuleVersion,
    bool IsEnabled, JsonElement? Configuration, string Recommendation, string Description = "", SeoSeverity? DefaultSeverity = null);

/// <summary>Typed access to a rule's <c>configuration_json</c>; a missing or malformed value falls back to the default.</summary>
public sealed class TechnicalRuleConfig
{
    private readonly JsonElement? _json;
    public TechnicalRuleConfig(JsonElement? json) => _json = json;

    public int GetInt(string name, int fallback) =>
        _json is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i)
            ? i
            : fallback;
}

/// <summary>A pure rule over an audit. Implementations are registered by <c>ITechnicalRule</c> assembly scan.</summary>
public interface ITechnicalRule
{
    /// <summary>Stable code, TECH-001..TECH-014 (GAP-08 added TECH-011..013, GAP-35 added TECH-014).</summary>
    string RuleCode { get; }

    IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config);
}

/// <summary>Outcome of one rule: its findings, or <see cref="Failed"/> when the rule threw (logged; never aborts the run).</summary>
public sealed record TechnicalRuleOutcome(TechnicalRuleDefinition Rule, IReadOnlyList<TechnicalFinding> Findings, bool Failed);

public static class TechnicalCategories
{
    /// <summary>Maps the rule category text to the persisted <see cref="SeoCategory"/> (Page Structure reuses Content).</summary>
    public static SeoCategory ToSeoCategory(string category) => category switch
    {
        "Indexability" => SeoCategory.Indexability,
        "Canonical & Redirects" => SeoCategory.CanonicalRedirects,
        "Links" => SeoCategory.Links,
        "Media" => SeoCategory.Media,
        "Security" => SeoCategory.Security, // GAP-08: TECH-012 / TECH-013, same category as the crawl-time HTTPS findings they own
        _ => SeoCategory.Content
    };
}

/// <summary>Robots directive parsing shared by the rules and the indexability classifier.</summary>
public static class TechnicalDirectives
{
    private static HashSet<string> Tokens(string? value)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(value)) return set;
        foreach (var raw in value.Split(','))
        {
            var token = raw.Trim();
            // "googlebot: noindex" - the directive follows the user-agent prefix.
            var colon = token.IndexOf(':');
            if (colon >= 0) token = token[(colon + 1)..].Trim();
            if (token.Length > 0) set.Add(token);
        }
        return set;
    }

    public static bool HasNoindex(string? value) => Tokens(value) is var t && (t.Contains("noindex") || t.Contains("none"));

    public static bool HasNofollow(string? value) => Tokens(value) is var t && (t.Contains("nofollow") || t.Contains("none"));
}
