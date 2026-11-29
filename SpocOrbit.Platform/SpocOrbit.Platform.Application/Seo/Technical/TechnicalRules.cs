using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Seo.Technical;

// DG-ON-004: TECH-001..TECH-010. Pure rules over stored page facts (no I/O, no HTML parsing). Facts-based rules look only at
// IsAnalyzable pages (extracted and not a redirect source) so a URL that redirects to another crawled page is not double counted;
// redirect sources are covered by TECH-006. GAP-08 adds TECH-011 (hreflang), TECH-012 (HTTPS) and TECH-013 (mixed content); TECH-012/013
// own the crawl-time SEO_NOT_HTTPS / SEO_MIXED_CONTENT checks (SeoRuleOwnership). GAP-35 adds TECH-014 (click depth). TECH-015 is not
// specified yet.

/// <summary>TECH-001 Missing Page Title.</summary>
public sealed class MissingTitleTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-001";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config) =>
        audit.Analyzable.Where(p => string.IsNullOrWhiteSpace(p.Title)).Select(p => new TechnicalFinding(p.Url, "No <title> tag"));
}

/// <summary>TECH-002 Duplicate Page Titles (case- and whitespace-insensitive, across analyzable pages of the audit).</summary>
public sealed class DuplicateTitleTechRule : ITechnicalRule
{
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string RuleCode => "TECH-002";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        var groups = audit.Analyzable
            .Where(p => !string.IsNullOrWhiteSpace(p.Title))
            .GroupBy(p => Spaces.Replace(p.Title!.Trim(), " ").ToLowerInvariant())
            .Where(g => g.Count() > 1);

        foreach (var g in groups)
        {
            foreach (var p in g.OrderBy(x => x.Url, StringComparer.Ordinal))
            {
                yield return new TechnicalFinding(p.Url, $"Title \"{p.Title!.Trim()}\" is shared by {g.Count()} pages");
            }
        }
    }
}

/// <summary>TECH-003 Missing Meta Description.</summary>
public sealed class MissingMetaDescriptionTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-003";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config) =>
        audit.Analyzable.Where(p => string.IsNullOrWhiteSpace(p.MetaDescription)).Select(p => new TechnicalFinding(p.Url, "No meta description"));
}

/// <summary>TECH-004 Noindex Directive Found. Page-level directives only (robots meta, X-Robots-Tag); robots.txt is never consulted.</summary>
public sealed class NoindexTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-004";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        foreach (var p in audit.Analyzable)
        {
            if (TechnicalDirectives.HasNoindex(p.RobotsMeta))
            {
                yield return new TechnicalFinding(p.Url, $"noindex in robots meta: {p.RobotsMeta}");
            }
            else if (TechnicalDirectives.HasNoindex(p.XRobotsTag))
            {
                yield return new TechnicalFinding(p.Url, $"noindex in X-Robots-Tag: {p.XRobotsTag}");
            }
        }
    }
}

/// <summary>TECH-005 Canonical Issues: missing, invalid, pointing to a different page, or to a target that fails or redirects.</summary>
public sealed class CanonicalTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-005";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        foreach (var p in audit.Analyzable)
        {
            var (status, issue, _) = TechnicalAnalysis.EvaluateCanonical(p, audit);
            if (status != TechnicalAnalysis.CanonicalValid)
            {
                yield return new TechnicalFinding(p.Url, issue ?? status);
            }
        }
    }
}

/// <summary>TECH-006 Redirect Chain: more hops than <c>maxHops</c> (default 1), or a loop. Uses the chain stored by the crawler.</summary>
public sealed class RedirectChainTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-006";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        var maxHops = Math.Max(1, config.GetInt("maxHops", 1));
        foreach (var p in audit.Pages.Where(p => p.RedirectChain.Count > 0))
        {
            var path = new[] { p.Url }.Concat(p.RedirectChain).ToList();
            if (path.Distinct(StringComparer.Ordinal).Count() < path.Count)
            {
                yield return new TechnicalFinding(p.Url, $"Redirect loop: {string.Join(" -> ", path)}");
            }
            else if (p.RedirectChain.Count > maxHops)
            {
                yield return new TechnicalFinding(p.Url, $"Redirect chain of {p.RedirectChain.Count} hops: {string.Join(" -> ", path)}");
            }
        }
    }
}

/// <summary>TECH-007 Broken Internal Links: internal links to crawled URLs that returned 4xx/5xx or failed. Uncrawled and
/// robots-blocked targets are unknown, not broken.</summary>
public sealed class BrokenInternalLinksTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-007";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        foreach (var p in audit.Analyzable)
        {
            var broken = p.Links.Where(l => l.Internal).Select(l => l.Url).Distinct(StringComparer.Ordinal)
                .Select(u => audit.ByUrl.TryGetValue(u, out var t) ? t : null)
                .Where(t => t is not null && !t.IsBlockedByRobotsTxt && (t.CrawlStatus == 2 || t.StatusCode is >= 400))
                .Select(t => t!)
                .ToList();
            if (broken.Count == 0) continue;

            var first = broken[0];
            yield return new TechnicalFinding(p.Url,
                $"{broken.Count} internal link(s) return 4xx/5xx, e.g. {first.Url} ({first.StatusCode?.ToString() ?? "failed"})");
        }
    }
}

/// <summary>TECH-008 Missing H1 Tag.</summary>
public sealed class MissingH1TechRule : ITechnicalRule
{
    public string RuleCode => "TECH-008";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config) =>
        audit.Analyzable.Where(p => p.Headings.All(h => h.Level != 1)).Select(p => new TechnicalFinding(p.Url, "No <h1> tag"));
}

/// <summary>TECH-009 Multiple H1 Tags.</summary>
public sealed class MultipleH1TechRule : ITechnicalRule
{
    public string RuleCode => "TECH-009";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        foreach (var p in audit.Analyzable)
        {
            var count = p.Headings.Count(h => h.Level == 1);
            if (count > 1)
            {
                yield return new TechnicalFinding(p.Url, $"{count} <h1> tags");
            }
        }
    }
}

/// <summary>TECH-010 Images Missing Alt Text (alt attribute absent; an empty alt is a deliberate decorative image).</summary>
public sealed class ImagesMissingAltTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-010";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        foreach (var p in audit.Analyzable)
        {
            var missing = p.Images.Count(i => i.AltMissing);
            if (missing > 0)
            {
                yield return new TechnicalFinding(p.Url, $"{missing} of {p.Images.Count} images are missing alt text");
            }
        }
    }
}

/// <summary>
/// GAP-08 TECH-011 Hreflang Issues: invalid code, missing self-reference, missing return link, or an alternate that fails, redirects or is
/// noindex. Only alternates crawled in this audit are checked; uncrawled (e.g. other domains) and robots-blocked ones are unknown, not
/// broken. One finding per page (the fingerprint is <c>code|url</c>), its evidence lists every issue type found.
/// </summary>
public sealed class HreflangTechRule : ITechnicalRule
{
    private const int MaxListed = 5;

    public string RuleCode => "TECH-011";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        foreach (var p in audit.Analyzable.Where(p => p.Hreflang.Count > 0))
        {
            var issues = new List<string>();

            var invalid = p.Hreflang.Select(h => h.Code).Where(c => !TechnicalHreflangCodes.IsValid(c)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (invalid.Count > 0) issues.Add($"Invalid hreflang code(s): {string.Join(", ", invalid.Take(MaxListed))}");

            if (!p.Hreflang.Any(h => string.Equals(h.Url, p.Url, StringComparison.Ordinal))) issues.Add("No self-referencing hreflang");

            var notIndexable = new List<string>();
            var noReturn = new List<string>();
            foreach (var url in p.Hreflang.Select(h => h.Url).Where(u => !string.Equals(u, p.Url, StringComparison.Ordinal)).Distinct(StringComparer.Ordinal))
            {
                // Only the crawled URL itself counts; a match on another page's final URL or a robots.txt skip is unknown.
                if (!audit.ByUrl.TryGetValue(url, out var target) || !string.Equals(target.Url, url, StringComparison.Ordinal) || target.IsBlockedByRobotsTxt) continue;

                if (TargetProblem(target) is { } problem) notIndexable.Add($"{url} ({problem})");
                else if (target.HasFacts && !target.Hreflang.Any(h => string.Equals(h.Url, p.Url, StringComparison.Ordinal))) noReturn.Add(url);
            }

            if (noReturn.Count > 0) issues.Add($"{noReturn.Count} alternate(s) do not link back, e.g. {noReturn[0]}");
            if (notIndexable.Count > 0) issues.Add($"{notIndexable.Count} alternate(s) are not indexable, e.g. {notIndexable[0]}");

            if (issues.Count > 0) yield return new TechnicalFinding(p.Url, string.Join("; ", issues));
        }
    }

    /// <summary>Why a crawled alternate cannot be indexed, or null when it can (or its status is unknown).</summary>
    private static string? TargetProblem(TechnicalPage t)
    {
        if (t.IsRedirected) return "redirects";
        if (t.StatusCode is { } code && code != 200) return code.ToString();
        if (t.StatusCode is null && t.CrawlStatus == 2) return "failed";
        if (TechnicalDirectives.HasNoindex(t.RobotsMeta) || TechnicalDirectives.HasNoindex(t.XRobotsTag)) return "noindex";
        return null;
    }
}

/// <summary>GAP-08 TECH-012 Page Not Served over HTTPS (owner of the crawl-time SEO_NOT_HTTPS check).</summary>
public sealed class HttpsTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-012";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config) =>
        audit.Analyzable.Where(p => TechnicalSchemes.IsHttp(p.Url)).Select(p => new TechnicalFinding(p.Url, "Page is served over HTTP, not HTTPS"));
}

/// <summary>
/// GAP-08 TECH-013 Mixed Content (owner of the crawl-time SEO_MIXED_CONTENT check): an HTTPS page that loads http:// images, scripts,
/// stylesheets or frames. Plain hyperlinks are never mixed content. HTTP pages are reported by TECH-012 only. Facts extracted before
/// extractor 1.3.0 hold no resource list, so those pages fall back to their http:// image URLs.
/// </summary>
public sealed class MixedContentTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-013";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        foreach (var p in audit.Analyzable.Where(p => TechnicalSchemes.IsHttps(p.Url)))
        {
            var insecure = (p.InsecureResources ?? p.Images.Select(i => i.Url).OfType<string>().ToList())
                .Where(TechnicalSchemes.IsHttp).Distinct(StringComparer.Ordinal).ToList();
            if (insecure.Count > 0)
            {
                yield return new TechnicalFinding(p.Url, $"{insecure.Count} resource(s) loaded over http://, e.g. {insecure[0]}");
            }
        }
    }
}

/// <summary>
/// GAP-35 TECH-014 Page Too Deep: a page more than <c>maxDepth</c> clicks (default 3) from the home page. Depth is the shortest path over
/// the stored internal links, not <c>crawl_pages.depth</c>, because the crawler stores sitemap and seed URLs at depth 0. Counted the way the
/// crawler counts: a redirect is not a click (a page and its redirect target share a depth) and canonicals are never followed.
/// Pages the walk cannot reach (not linked in this crawl) and crawls without a Homepage row produce no finding.
/// </summary>
public sealed class ClickDepthTechRule : ITechnicalRule
{
    public string RuleCode => "TECH-014";

    public IEnumerable<TechnicalFinding> Evaluate(TechnicalAuditContext audit, TechnicalRuleConfig config)
    {
        var maxDepth = Math.Max(1, config.GetInt("maxDepth", 3));
        var home = audit.Pages.FirstOrDefault(p => p.IsHomepage);
        if (home is null) yield break;

        // 0-1 BFS: links cost one click (pushed to the back), redirects cost none (pushed to the front).
        var depth = new Dictionary<Guid, int> { [home.CrawlPageId] = 0 };
        var via = new Dictionary<Guid, TechnicalPage>();
        var queue = new LinkedList<TechnicalPage>();
        queue.AddFirst(home);

        while (queue.First is { } node)
        {
            queue.RemoveFirst();
            var page = node.Value;
            var d = depth[page.CrawlPageId];

            if (page.IsRedirected && page.FinalUrl is not null && audit.ByUrl.TryGetValue(page.FinalUrl, out var target) &&
                Relax(target, d, via.GetValueOrDefault(page.CrawlPageId)))
            {
                queue.AddFirst(target);
            }

            if (!page.HasFacts) continue; // no stored links: the path stops here
            foreach (var url in page.Links.Where(l => l.Internal).Select(l => l.Url).Distinct(StringComparer.Ordinal))
            {
                if (audit.ByUrl.TryGetValue(url, out var next) && Relax(next, d + 1, page))
                {
                    queue.AddLast(next);
                }
            }
        }

        foreach (var p in audit.Analyzable.OrderBy(p => p.Url, StringComparer.Ordinal))
        {
            if (depth.TryGetValue(p.CrawlPageId, out var d) && d > maxDepth)
            {
                var parent = via.GetValueOrDefault(p.CrawlPageId);
                yield return new TechnicalFinding(p.Url,
                    $"{d} clicks from the home page in this crawl (maxDepth {maxDepth}){(parent is null ? string.Empty : $", e.g. via {parent.Url}")}");
            }
        }

        bool Relax(TechnicalPage to, int d, TechnicalPage? from)
        {
            if (depth.TryGetValue(to.CrawlPageId, out var known) && known <= d) return false;
            depth[to.CrawlPageId] = d;
            if (from is not null) via[to.CrawlPageId] = from;
            return true;
        }
    }
}

/// <summary>GAP-08: URL scheme checks shared by TECH-012 and TECH-013.</summary>
internal static class TechnicalSchemes
{
    public static bool IsHttp(string? url) => url is not null && url.StartsWith("http://", StringComparison.OrdinalIgnoreCase);

    public static bool IsHttps(string? url) => url is not null && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}
