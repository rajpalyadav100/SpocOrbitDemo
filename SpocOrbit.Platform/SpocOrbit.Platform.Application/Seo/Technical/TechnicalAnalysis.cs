using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Application.Models.Technical;

namespace SpocOrbit.Platform.Application.Seo.Technical;

/// <summary>
/// DG-ON-004: shared pure evaluation of canonicals and indexability, used by the rules, the evaluation snapshot and the
/// analysis tabs so all three always agree (AC8). Robots.txt crawl restrictions are a separate class from page-level
/// noindex (AC5); a robots.txt that permits crawling is never treated as evidence that a page is indexable.
/// </summary>
public static class TechnicalAnalysis
{
    // ---- canonicals ----

    public const string CanonicalValid = "Valid";
    public const string CanonicalMissing = "Missing";
    public const string CanonicalInvalid = "Invalid";
    public const string CanonicalDifferent = "Different";
    public const string CanonicalTargetFails = "TargetFails";
    public const string CanonicalTargetRedirects = "TargetRedirects";

    /// <summary>Compares the canonical with the page itself and with the crawled canonical target. Valid = self-referencing.</summary>
    public static (string Status, string? Issue, string? Normalized) EvaluateCanonical(TechnicalPage page, TechnicalAuditContext audit)
    {
        if (string.IsNullOrWhiteSpace(page.CanonicalUrl))
        {
            return (CanonicalMissing, "Canonical tag not found", null);
        }

        var baseUri = Uri.TryCreate(page.FinalUrl ?? page.Url, UriKind.Absolute, out var b) ? b : null;
        var normalized = UrlNormalizer.Normalize(page.CanonicalUrl, baseUri);
        if (normalized is null)
        {
            return (CanonicalInvalid, "Canonical is not a valid http(s) URL", null);
        }

        if (normalized == page.Url || normalized == page.FinalUrl)
        {
            return (CanonicalValid, null, normalized);
        }

        if (audit.ByUrl.TryGetValue(normalized, out var target))
        {
            if (target.CrawlStatus == 2 || target.StatusCode is >= 400)
            {
                return (CanonicalTargetFails, $"Canonical target {normalized} returns {(target.StatusCode?.ToString() ?? "an error")}", normalized);
            }
            if (target.IsRedirected && target.Url == normalized)
            {
                return (CanonicalTargetRedirects, $"Canonical target {normalized} redirects to {target.FinalUrl ?? target.RedirectChain.LastOrDefault()}", normalized);
            }
        }

        return (CanonicalDifferent, $"Canonical points to a different page: {normalized}", normalized);
    }

    // ---- indexability ----

    // The values are the labels shown in the UI and used as the indexability tab's filter values.
    public const string Indexable = "Indexable";
    public const string Noindex = "Noindex";
    public const string Nofollow = "Nofollow";
    public const string RobotsBlocked = "Robots.txt blocked";
    public const string CanonicalConflict = "Canonical conflict";
    public const string Redirected = "Redirected";
    public const string Other = "Other";

    /// <summary>Display order of the breakdown.</summary>
    public static readonly IReadOnlyList<string> IndexabilityKeys =
        new[] { Indexable, Noindex, Nofollow, RobotsBlocked, CanonicalConflict, Redirected, Other };

    /// <summary>One class per page, evaluated in precedence order, with the decision source and evidence.</summary>
    public static (string Key, string Source, string Evidence) Classify(TechnicalPage page, TechnicalAuditContext audit)
    {
        if (page.IsBlockedByRobotsTxt)
        {
            return (RobotsBlocked, "robots.txt", page.SkippedReason ?? "Blocked by robots.txt.");
        }

        if (page.IsRedirected)
        {
            var target = page.FinalUrl ?? page.RedirectChain.LastOrDefault() ?? "unknown";
            return (Redirected, "redirect", $"Redirects to {target}");
        }

        if (!page.HasFacts)
        {
            var why = page.SkippedReason ?? (page.StatusCode is { } s ? $"HTTP {s}" : $"Not extracted ({page.ExtractionStatus})");
            return (Other, "crawl", why);
        }

        if (TechnicalDirectives.HasNoindex(page.RobotsMeta))
        {
            return (Noindex, "meta robots", $"robots meta: {page.RobotsMeta}");
        }
        if (TechnicalDirectives.HasNoindex(page.XRobotsTag))
        {
            return (Noindex, "X-Robots-Tag", $"X-Robots-Tag: {page.XRobotsTag}");
        }

        var canonical = EvaluateCanonical(page, audit);
        if (canonical.Status is CanonicalDifferent or CanonicalTargetFails or CanonicalTargetRedirects or CanonicalInvalid)
        {
            return (CanonicalConflict, "canonical", canonical.Issue ?? "Canonical conflict");
        }

        if (TechnicalDirectives.HasNofollow(page.RobotsMeta))
        {
            return (Nofollow, "meta robots", $"robots meta: {page.RobotsMeta}");
        }
        if (TechnicalDirectives.HasNofollow(page.XRobotsTag))
        {
            return (Nofollow, "X-Robots-Tag", $"X-Robots-Tag: {page.XRobotsTag}");
        }

        return (Indexable, "page directives", "No noindex, canonical conflict or redirect found");
    }

    /// <summary>Per-class counts over every page of the audit, in <see cref="IndexabilityKeys"/> order (zero classes included).</summary>
    public static IReadOnlyList<TechnicalIndexabilityCountDto> Breakdown(TechnicalAuditContext audit)
    {
        var counts = audit.Pages.GroupBy(p => Classify(p, audit).Key).ToDictionary(g => g.Key, g => g.Count());
        var total = audit.Pages.Count;
        return IndexabilityKeys
            .Select(k => new TechnicalIndexabilityCountDto(k, counts.GetValueOrDefault(k),
                total == 0 ? 0 : Math.Round(100.0 * counts.GetValueOrDefault(k) / total, 1)))
            .ToList();
    }

    /// <summary>SpocOrbit heuristic: share of crawled pages classified Indexable (0-100). Not a search-engine measurement.</summary>
    public static int Score(IReadOnlyList<TechnicalIndexabilityCountDto> breakdown, int totalPages)
    {
        if (totalPages == 0) return 0;
        var indexable = breakdown.FirstOrDefault(b => b.Type == Indexable)?.Pages ?? 0;
        return (int)Math.Round(100.0 * indexable / totalPages, MidpointRounding.AwayFromZero);
    }
}
