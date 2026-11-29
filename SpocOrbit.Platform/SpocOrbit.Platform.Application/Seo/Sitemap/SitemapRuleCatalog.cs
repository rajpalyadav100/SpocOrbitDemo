using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Sitemap;

/// <summary>
/// BE-ON-008: code-defined, versioned catalog of SM-001..SM-011. Changing a rule's meaning bumps <see cref="Version"/>; severity can be tuned per rule through
/// <c>SitemapAuditOptions.SeverityOverrides</c> without changing the evaluator. A URL missing from the crawl (SM-007) is only informational by default and a
/// redirect (SM-005) is a warning, because neither is automatically a broken URL.
/// </summary>
public static class SitemapRuleCatalog
{
    public const string Version = "1.0.0";

    private static SitemapRuleDefinition Def(string code, string name, SeoSeverity severity, string description, string recommendation) =>
        new(code, name, severity, Version, description, recommendation);

    /// <summary>Default definitions in rule-code order.</summary>
    public static IReadOnlyList<SitemapRuleDefinition> Defaults { get; } = new[]
    {
        Def("SM-001", "Invalid Sitemap XML", SeoSeverity.Error, "The sitemap could not be parsed as valid sitemap XML.",
            "Fix the XML syntax error, make sure every tag is opened and closed, and validate the file before resubmitting it."),
        Def("SM-002", "Invalid URL Format", SeoSeverity.Warning, "The sitemap contains a URL that is malformed or outside the website.",
            "List only absolute http(s) URLs of this website, properly encoded, with no credentials."),
        Def("SM-003", "URL Canonical Conflict", SeoSeverity.Warning, "The sitemap URL differs from the canonical URL declared by the page.",
            "List the canonical URL in the sitemap, or correct the page's canonical tag."),
        Def("SM-004", "Not Found (4xx)", SeoSeverity.Error, "The sitemap URL returned a client error in the crawl.",
            "Remove the URL from the sitemap or restore the page."),
        Def("SM-005", "Redirecting URL (3xx)", SeoSeverity.Warning, "The sitemap URL redirects to another URL.",
            "List the final destination URL instead of the redirecting one."),
        Def("SM-006", "Server Error (5xx)", SeoSeverity.Error, "The sitemap URL returned a server error in the crawl.",
            "Fix the server error, or remove the URL from the sitemap until it works."),
        Def("SM-007", "Sitemap URL Not Crawled", SeoSeverity.Info, "The sitemap URL was not found in the selected crawl.",
            "Check whether the crawl limits or rules excluded the page, or whether the page is unreachable from internal links."),
        Def("SM-008", "Sitemap and Robots Conflict", SeoSeverity.Warning, "The sitemap URL is disallowed by robots.txt.",
            "Allow the URL in robots.txt or remove it from the sitemap."),
        Def("SM-009", "Invalid Sitemap Reference", SeoSeverity.Error, "A sitemap reference (robots.txt or sitemap index) is invalid, out of scope or unreachable.",
            "Correct the sitemap reference so it points to a reachable sitemap of this website."),
        Def("SM-010", "Duplicate Sitemap URL", SeoSeverity.Warning, "The same normalized URL is listed more than once in the sitemap data.",
            "Keep each URL once across the sitemaps."),
        Def("SM-011", "Invalid Sitemap Metadata", SeoSeverity.Warning, "A lastmod, changefreq or priority value is invalid.",
            "Use W3C datetime for lastmod, a standard changefreq value, and a priority between 0.0 and 1.0.")
    };

    /// <summary>Definitions with the configured severity overrides applied (unknown codes or values are ignored).</summary>
    public static IReadOnlyList<SitemapRuleDefinition> Resolve(IReadOnlyDictionary<string, string>? overrides)
    {
        if (overrides is null || overrides.Count == 0) return Defaults;
        return Defaults.Select(d =>
            overrides.TryGetValue(d.RuleCode, out var value) && Enum.TryParse<SeoSeverity>(value, true, out var severity) && Enum.IsDefined(severity)
                ? d with { Severity = severity }
                : d).ToList();
    }

    /// <summary>Stable across runs and crawl jobs: the same rule, URL and sitemap/reference gives the same fingerprint, so a retried or repeated run updates the
    /// existing finding instead of creating a second one.</summary>
    public static string Fingerprint(string ruleCode, string url, string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ruleCode}|{url}|{key}")));
}
