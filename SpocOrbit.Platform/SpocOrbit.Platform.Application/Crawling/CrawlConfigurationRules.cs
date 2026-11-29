using SpocOrbit.Platform.Application.Configuration;
using SpocOrbit.Platform.Application.Models.Crawl;

namespace SpocOrbit.Platform.Application.Crawling;

/// <summary>
/// DG-ON-002: pure rules for crawl limits and discovery inputs. Saving a configuration is strict (out-of-range values are rejected);
/// starting a run clamps to the server ceilings and the plan page limit so a downgraded plan can never be exceeded.
/// </summary>
public static class CrawlConfigurationRules
{
    private const int MaxSeedUrlLength = 2048;

    public static CrawlLimitsDto ServerMaximums(CrawlerOptions o) => new(
        o.ServerMaxPages, o.ServerMaxDepth, o.ServerMaxTimeLimitSeconds, o.ServerMaxPageSizeBytes,
        o.ServerMaxConcurrency, o.ServerMaxRequestsPerHostSecond);

    /// <summary>
    /// Safe defaults for a website with no saved configuration. DG-CRAWL-XXX: when the plan's pages-per-website limit is known
    /// it is the default page cap (within the server ceiling), so an unconfigured website can use its full allowance; the global
    /// <see cref="CrawlerOptions.MaxPages"/> applies only when no plan limit is known.
    /// </summary>
    public static CrawlLimitsDto Defaults(CrawlerOptions o, long? planMaxPages = null) => Clamp(new CrawlLimitsDto(
        planMaxPages is { } plan ? (int)Math.Min(Math.Max(1, plan), o.ServerMaxPages) : o.MaxPages,
        o.MaxDepth, o.DefaultTimeLimitSeconds, o.MaxResponseBytes, o.Concurrency, o.DefaultRequestsPerHostSecond), o, planMaxPages);

    /// <summary>Clamps every limit to the server ceilings and the page count to the plan limit (when known).</summary>
    public static CrawlLimitsDto Clamp(CrawlLimitsDto l, CrawlerOptions o, long? planMaxPages)
    {
        var maxPages = Math.Min(Math.Max(1, l.MaxPages), o.ServerMaxPages);
        if (planMaxPages is { } plan)
        {
            maxPages = (int)Math.Min(maxPages, Math.Max(1, plan));
        }
        return new CrawlLimitsDto(
            maxPages,
            Math.Min(Math.Max(0, l.MaxDepth), o.ServerMaxDepth),
            Math.Min(Math.Max(1, l.TimeLimitSeconds), o.ServerMaxTimeLimitSeconds),
            Math.Min(Math.Max(1024, l.MaxPageSizeBytes), o.ServerMaxPageSizeBytes),
            Math.Min(Math.Max(1, l.MaxConcurrency), o.ServerMaxConcurrency),
            Math.Min(Math.Max(0.1m, l.RequestsPerHostSecond), o.ServerMaxRequestsPerHostSecond));
    }

    /// <summary>Returns validation errors (empty when valid) for limits that fall outside the server ceilings or the plan limit.</summary>
    public static Dictionary<string, string[]> ValidateLimits(CrawlLimitsDto l, CrawlerOptions o, long? planMaxPages)
    {
        var errors = new Dictionary<string, string[]>();
        Check(errors, "limits.maxPages", l.MaxPages, 1, o.ServerMaxPages);
        Check(errors, "limits.maxDepth", l.MaxDepth, 0, o.ServerMaxDepth);
        Check(errors, "limits.timeLimitSeconds", l.TimeLimitSeconds, 1, o.ServerMaxTimeLimitSeconds);
        Check(errors, "limits.maxPageSizeBytes", l.MaxPageSizeBytes, 1024, o.ServerMaxPageSizeBytes);
        Check(errors, "limits.maxConcurrency", l.MaxConcurrency, 1, o.ServerMaxConcurrency);
        if (l.RequestsPerHostSecond <= 0 || l.RequestsPerHostSecond > o.ServerMaxRequestsPerHostSecond)
        {
            errors["limits.requestsPerHostSecond"] = new[] { $"Must be greater than 0 and at most {o.ServerMaxRequestsPerHostSecond}." };
        }
        if (planMaxPages is { } plan && l.MaxPages > plan && !errors.ContainsKey("limits.maxPages"))
        {
            errors["limits.maxPages"] = new[] { $"Your plan allows at most {plan} pages per website." };
        }
        return errors;
    }

    /// <summary>
    /// Validates seed URLs: absolute http(s), no credentials, bounded length and count, not an IP literal or internal host name,
    /// and inside the website's scope (same site or an allowed domain). Returns the normalised, de-duplicated URLs.
    /// </summary>
    public static (IReadOnlyList<string> Urls, Dictionary<string, string[]> Errors) ValidateSeedUrls(
        IReadOnlyList<string>? seeds, Uri site, IReadOnlyList<string> allowedDomains, CrawlerOptions o)
    {
        var errors = new Dictionary<string, string[]>();
        var result = new List<string>();
        var messages = new List<string>();
        var list = seeds ?? Array.Empty<string>();

        if (list.Count > o.MaxSeedUrls)
        {
            messages.Add($"At most {o.MaxSeedUrls} seed URLs are allowed.");
        }

        for (var i = 0; i < list.Count && i < o.MaxSeedUrls; i++)
        {
            var raw = list[i];
            if (string.IsNullOrWhiteSpace(raw) || raw.Length > MaxSeedUrlLength)
            {
                messages.Add($"Seed URL #{i + 1} is empty or longer than {MaxSeedUrlLength} characters.");
                continue;
            }

            var normalized = UrlNormalizer.NormalizeForCrawl(raw);
            if (normalized is null || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
            {
                messages.Add($"Seed URL #{i + 1} must be an absolute http or https URL without credentials.");
                continue;
            }
            if (HostPolicy.IsIpLiteral(uri.Host) || HostPolicy.IsForbiddenHostName(uri.Host))
            {
                messages.Add($"Seed URL #{i + 1} points to a host that is not allowed.");
                continue;
            }
            if (!HostPolicy.IsInScope(site, uri, o.AllowSubdomains, allowedDomains))
            {
                messages.Add($"Seed URL #{i + 1} is outside the website's domain and allowed domains.");
                continue;
            }
            if (!result.Contains(normalized, StringComparer.Ordinal))
            {
                result.Add(normalized);
            }
        }

        if (messages.Count > 0)
        {
            errors["seedUrls"] = messages.ToArray();
        }
        return (result, errors);
    }

    /// <summary>Validates and normalises allowed domains (lower-case, de-duplicated, public-style names only).</summary>
    public static (IReadOnlyList<string> Domains, Dictionary<string, string[]> Errors) ValidateAllowedDomains(
        IReadOnlyList<string>? domains, CrawlerOptions o)
    {
        var errors = new Dictionary<string, string[]>();
        var result = new List<string>();
        var messages = new List<string>();
        var list = domains ?? Array.Empty<string>();

        if (list.Count > o.MaxAllowedDomains)
        {
            messages.Add($"At most {o.MaxAllowedDomains} allowed domains are permitted.");
        }

        for (var i = 0; i < list.Count && i < o.MaxAllowedDomains; i++)
        {
            var d = (list[i] ?? string.Empty).Trim().TrimEnd('.').ToLowerInvariant();
            if (!HostPolicy.IsValidDomain(d))
            {
                messages.Add($"Allowed domain #{i + 1} is not a valid public domain name.");
                continue;
            }
            if (!result.Contains(d))
            {
                result.Add(d);
            }
        }

        if (messages.Count > 0)
        {
            errors["allowedDomains"] = messages.ToArray();
        }
        return (result, errors);
    }

    /// <summary>
    /// DG-ON-017: validates include/exclude URL patterns (count, length) and returns them trimmed and de-duplicated. Matching reuses
    /// <see cref="UrlPatternSet"/> ("*" glob or case-insensitive substring, time-boxed).
    /// </summary>
    public static (IReadOnlyList<string> Patterns, Dictionary<string, string[]> Errors) ValidatePatterns(
        IReadOnlyList<string>? patterns, string key, CrawlerOptions o)
    {
        var errors = new Dictionary<string, string[]>();
        var list = patterns ?? Array.Empty<string>();
        if (list.Count > o.MaxUrlPatterns)
        {
            errors[key] = new[] { $"At most {o.MaxUrlPatterns} patterns are allowed." };
            return (Array.Empty<string>(), errors);
        }
        if (list.Any(p => string.IsNullOrWhiteSpace(p) || p.Trim().Length > UrlPatternSet.MaxPatternLength))
        {
            errors[key] = new[] { $"Patterns must be 1-{UrlPatternSet.MaxPatternLength} characters." };
            return (Array.Empty<string>(), errors);
        }
        return (list.Select(p => p.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), errors);
    }

    /// <summary>DG-ON-017: a website's retry count must stay within 0..<see cref="CrawlerOptions.ServerMaxRetries"/>.</summary>
    public static Dictionary<string, string[]> ValidateRetries(int maxRetries, CrawlerOptions o)
    {
        var errors = new Dictionary<string, string[]>();
        Check(errors, "execution.maxRetries", maxRetries, 0, o.ServerMaxRetries);
        return errors;
    }

    private static void Check(Dictionary<string, string[]> errors, string key, long value, long min, long max)
    {
        if (value < min || value > max)
        {
            errors[key] = new[] { $"Must be between {min} and {max}." };
        }
    }
}

/// <summary>
/// DG-ON-017: crawl source chosen on the Settings page, persisted as seo_audit_configurations.crawl_source_mode and mapped onto the
/// existing discovery flags: WebsiteUrl = homepage + links, XmlSitemap = sitemap URLs (+ links), ExistingUrls = homepage + the URLs
/// fetched by the website's previous completed crawl (+ links).
/// </summary>
public static class CrawlSourceModes
{
    public const string WebsiteUrl = "WebsiteUrl";
    public const string XmlSitemap = "XmlSitemap";
    public const string ExistingUrls = "ExistingUrls";

    public static readonly IReadOnlyList<string> All = new[] { WebsiteUrl, XmlSitemap, ExistingUrls };

    /// <summary>The canonical mode for <paramref name="value"/> (case-insensitive), or null when unknown.</summary>
    public static string? Find(string? value) =>
        All.FirstOrDefault(m => string.Equals(m, value?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Mode of a configuration saved before the mode existed (or never saved): sitemap-only = XmlSitemap, else WebsiteUrl.</summary>
    public static string Derive(string? saved, bool discoverHomepage, bool discoverSitemap) =>
        Find(saved) ?? (!discoverHomepage && discoverSitemap ? XmlSitemap : WebsiteUrl);
}
