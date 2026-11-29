using System.Globalization;
using SpocOrbit.Platform.Application.Crawling;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Seo.Sitemap;

/// <summary>
/// BE-ON-008: pure, deterministic evaluation of SM-001..SM-011 over the discovered sitemap files and the audit's crawl facts. URLs are compared with the shared
/// <see cref="UrlNormalizer"/> (the same normalization the crawl uses), so host casing, default ports, tracking parameters and trailing slashes never create false
/// mismatches. A URL absent from the crawl is only reported when crawl data exists (otherwise the comparison is "Unavailable", never zero matches), a redirect is
/// not treated as broken, and 401/403/429 are not treated as "not found". Every finding carries the evidence that explains it, never the sitemap payload.
/// </summary>
public static class SitemapRuleEvaluator
{
    private const int EvidenceChars = 1000;

    private static readonly string[] ChangeFrequencies = { "always", "hourly", "daily", "weekly", "monthly", "yearly", "never" };

    private static readonly string[] LastModFormats =
    {
        "yyyy", "yyyy-MM", "yyyy-MM-dd",
        "yyyy-MM-ddTHH:mmzzz", "yyyy-MM-ddTHH:mm:sszzz", "yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz",
        "yyyy-MM-ddTHH:mm'Z'", "yyyy-MM-ddTHH:mm:ss'Z'", "yyyy-MM-ddTHH:mm:ss.FFFFFFF'Z'"
    };

    /// <summary>Turns one parsed entry into a URL entry: normalizes the URL (SM-002 when unusable or out of scope) and validates the metadata (SM-011).</summary>
    public static SitemapUrlEntry BuildEntry(SitemapEntry raw, Func<Uri, bool> inScope)
    {
        var e = new SitemapUrlEntry { RawLoc = raw.Loc, LastModRaw = Truncate(raw.LastMod, 100) };

        var normalized = UrlNormalizer.NormalizeForCrawl(raw.Loc);
        if (normalized is null || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri))
        {
            e.FormatError = string.IsNullOrWhiteSpace(raw.Loc) ? "The <loc> element is missing or empty." : "Not a valid absolute http(s) URL.";
        }
        else
        {
            e.Normalized = normalized;
            if (!inScope(uri)) e.FormatError = "The URL host is outside the website scope.";
        }

        if (!string.IsNullOrWhiteSpace(raw.LastMod))
        {
            if (DateTimeOffset.TryParseExact(raw.LastMod.Trim(), LastModFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when))
                e.LastModifiedAt = when;
            else
                e.MetadataProblems.Add($"lastmod '{Truncate(raw.LastMod.Trim(), 40)}' is not a W3C datetime.");
        }

        if (!string.IsNullOrWhiteSpace(raw.ChangeFreq))
        {
            var freq = raw.ChangeFreq.Trim().ToLowerInvariant();
            if (ChangeFrequencies.Contains(freq)) e.ChangeFrequency = freq;
            else e.MetadataProblems.Add($"changefreq '{Truncate(raw.ChangeFreq.Trim(), 40)}' is not a standard value.");
        }

        if (!string.IsNullOrWhiteSpace(raw.Priority))
        {
            if (decimal.TryParse(raw.Priority.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var p) && p is >= 0m and <= 1m)
                e.Priority = Math.Round(p, 2);
            else
                e.MetadataProblems.Add($"priority '{Truncate(raw.Priority.Trim(), 40)}' is not between 0.0 and 1.0.");
        }

        return e;
    }

    public static SitemapEvaluation Evaluate(SitemapAuditContext ctx, IReadOnlyList<SitemapRuleDefinition> definitions)
    {
        var severity = definitions.ToDictionary(d => d.RuleCode, d => d.Severity, StringComparer.Ordinal);
        var findings = new List<SitemapFinding>();

        void Add(string rule, string url, string? normalized, SitemapFileRecord? file, string sitemapUrl, string evidence, string key, SitemapUrlEntry? entry = null) =>
            findings.Add(new SitemapFinding(rule, url, normalized, sitemapUrl, null, Truncate(evidence, EvidenceChars)!, key, entry, file));

        // ---- file level: SM-001 (XML) and SM-009 (references) ----
        foreach (var f in ctx.Files.Where(x => x.Recorded))
        {
            if (f.ParseError is not null)
            {
                var at = f.ErrorLine is { } line ? $" at line {line}{(f.ErrorColumn is { } col ? $", column {col}" : string.Empty)}" : string.Empty;
                Add("SM-001", f.Url, null, f, f.Url, $"XML parse error{at}: {f.ParseError}", f.Url);
            }
            // The key includes the referencing sitemap: two indexes pointing at the same bad child are two findings, not one.
            foreach (var c in f.ChildProblems) Add("SM-009", c.Reference, null, f, f.Url, c.Reason, f.Url + "|" + c.Reference);
        }
        foreach (var c in ctx.RobotsProblems) Add("SM-009", c.Reference, null, null, ctx.RobotsUrl, c.Reason, ctx.RobotsUrl + "|" + c.Reference);

        // ---- URL level ----
        var pageByKey = new Dictionary<string, SitemapCrawlPage>(StringComparer.Ordinal);
        foreach (var p in ctx.Pages)
        {
            if (UrlNormalizer.NormalizeForCrawl(p.Url) is { } k) pageByKey.TryAdd(k, p);
        }

        var seen = new Dictionary<string, SitemapFileRecord>(StringComparer.Ordinal);
        var unique = new List<SitemapUrlEntry>();

        foreach (var f in ctx.Files.Where(x => x.Recorded && x.ParseError is null))
        {
            foreach (var e in f.Entries)
            {
                // Valid URLs are de-duplicated across the whole run; unusable ones only inside their own file (they are never "the same page").
                var dedupeKey = e.FormatError is null ? e.HashKey : f.Url + "|" + e.HashKey;
                if (seen.TryGetValue(dedupeKey, out var first))
                {
                    e.IsDuplicate = true;
                    if (e.FormatError is null)
                    {
                        Add("SM-010", e.Normalized!, e.Normalized, f, f.Url,
                            ReferenceEquals(first, f) ? "The URL is listed more than once in this sitemap." : $"The URL is also listed in {first.Url}.", f.Url);
                    }
                    continue;
                }
                seen[dedupeKey] = f;
                unique.Add(e);

                if (e.MetadataProblems.Count > 0)
                {
                    Add("SM-011", e.RawLoc, e.Normalized, f, f.Url, string.Join(" ", e.MetadataProblems), f.Url, e);
                }

                if (e.FormatError is not null)
                {
                    Add("SM-002", e.RawLoc, e.Normalized, f, f.Url, $"{e.FormatError} Value: {Truncate(e.RawLoc, 200)}", f.Url + "|" + e.RawLoc, e);
                    continue;
                }

                var url = e.Normalized!;
                var uri = new Uri(url);

                if (ctx.RobotsAvailable && string.Equals(uri.Host, ctx.Site.Host, StringComparison.OrdinalIgnoreCase) && !ctx.Robots.IsAllowed(uri.PathAndQuery))
                {
                    Add("SM-008", url, url, f, f.Url, "The URL is disallowed by the website's robots.txt.", f.Url, e);
                }

                if (!ctx.CrawlDataAvailable)
                {
                    // No crawl data: unknown, not "missing". Nothing below can be decided.
                    e.CanonicalMatch = SitemapCanonicalStatuses.Unavailable;
                    continue;
                }

                if (!pageByKey.TryGetValue(url, out var page))
                {
                    e.IsFoundInCrawl = false;
                    Add("SM-007", url, url, f, f.Url, "The URL was not found in the selected crawl (it may be outside the crawl limits or rules).", f.Url, e);
                    continue;
                }

                CompareWithPage(e, page, url, f, Add);
            }
        }

        // ---- per-URL status ----
        foreach (var g in findings.Where(x => x.Entry is not null).GroupBy(x => x.Entry!))
        {
            var entry = g.Key;
            entry.IssueCount = g.Count();
            var worst = g.Max(x => severity.GetValueOrDefault(x.RuleCode, SeoSeverity.Info));
            entry.ValidationStatus = worst == SeoSeverity.Error ? SitemapValidationStatuses.Invalid
                : worst == SeoSeverity.Warning ? SitemapValidationStatuses.Warning
                : SitemapValidationStatuses.Valid;
            entry.Message = Truncate(string.Join(" | ", g.Select(x => $"{x.RuleCode}: {x.Evidence}")), EvidenceChars);
        }

        // A noindex page listed in the sitemap is a warning on the URL; the approved rule list has no code for it, so it is not a finding.
        foreach (var e in unique.Where(x => x.IsIndexable == false))
        {
            if (e.ValidationStatus == SitemapValidationStatuses.Valid) e.ValidationStatus = SitemapValidationStatuses.Warning;
            e.Message = Truncate(string.IsNullOrEmpty(e.Message) ? "The page is noindex but listed in the sitemap." : e.Message + " | The page is noindex but listed in the sitemap.", EvidenceChars);
        }

        // ---- file status ----
        foreach (var f in ctx.Files)
        {
            f.ValidationStatus = f.FetchFailed ? SitemapValidationStatuses.Failed
                : f.ParseError is not null ? SitemapValidationStatuses.Invalid
                : f.Warnings.Count > 0 || f.ChildProblems.Count > 0 || f.Entries.Any(e => !e.IsDuplicate && e.ValidationStatus != SitemapValidationStatuses.Valid) ? SitemapValidationStatuses.Warning
                : SitemapValidationStatuses.Valid;
        }

        return new SitemapEvaluation(findings, BuildComparison(ctx, unique));
    }

    private static void CompareWithPage(SitemapUrlEntry e, SitemapCrawlPage page, string url, SitemapFileRecord file,
        Action<string, string, string?, SitemapFileRecord?, string, string, string, SitemapUrlEntry?> add)
    {
        e.IsFoundInCrawl = true;
        e.CrawlStatusCode = page.StatusCode;
        e.LastCrawledAt = page.FetchedAt;

        var finalKey = UrlNormalizer.NormalizeForCrawl(page.FinalUrl);
        var redirected = page.StatusCode is >= 300 and < 400 || (finalKey is not null && !string.Equals(finalKey, url, StringComparison.Ordinal));
        if (redirected)
        {
            add("SM-005", url, url, file, file.Url, $"{url} redirects to {(string.IsNullOrWhiteSpace(page.FinalUrl) ? "another URL" : page.FinalUrl)} (crawl status {page.StatusCode?.ToString(CultureInfo.InvariantCulture) ?? "unknown"}).", file.Url, e);
        }

        // 401, 403 and 429 mean "access limited", not "missing": they are not reported as 4xx errors.
        if (page.StatusCode is >= 400 and < 500 and not (401 or 403 or 429))
        {
            add("SM-004", url, url, file, file.Url, $"The crawl received HTTP {page.StatusCode} for this URL.", file.Url, e);
        }
        else if (page.StatusCode is >= 500)
        {
            add("SM-006", url, url, file, file.Url, $"The crawl received HTTP {page.StatusCode} for this URL.", file.Url, e);
        }

        if (string.IsNullOrWhiteSpace(page.CanonicalUrl))
        {
            e.CanonicalMatch = SitemapCanonicalStatuses.Unavailable;
        }
        else
        {
            Uri.TryCreate(page.Url, UriKind.Absolute, out var pageUri);
            var canonical = UrlNormalizer.NormalizeForCrawl(page.CanonicalUrl, pageUri);
            if (canonical is null)
            {
                e.CanonicalMatch = SitemapCanonicalStatuses.Unavailable;
            }
            else
            {
                e.CanonicalUrl = canonical;
                if (string.Equals(canonical, url, StringComparison.Ordinal))
                {
                    e.CanonicalMatch = SitemapCanonicalStatuses.Match;
                }
                else
                {
                    e.CanonicalMatch = SitemapCanonicalStatuses.Conflict;
                    add("SM-003", url, url, file, file.Url, $"The sitemap lists {url} but the page's canonical URL is {canonical}.", file.Url, e);
                }
            }
        }

        // Indexability is only known when the page facts were extracted.
        if (page.ExtractionStatus == 1)
        {
            e.IsIndexable = !(Contains(page.RobotsMeta, "noindex") || Contains(page.XRobotsTag, "noindex"));
        }
    }

    private static SitemapComparisonStats BuildComparison(SitemapAuditContext ctx, IReadOnlyList<SitemapUrlEntry> unique)
    {
        var sitemapKeys = new HashSet<string>(unique.Where(u => u.FormatError is null && u.Normalized is not null).Select(u => u.Normalized!), StringComparer.Ordinal);

        var crawlOnly = new HashSet<string>(StringComparer.Ordinal);
        if (ctx.CrawlDataAvailable)
        {
            foreach (var p in ctx.Pages)
            {
                if (!IsEvaluable(p)) continue;
                var key = UrlNormalizer.NormalizeForCrawl(p.Url);
                if (key is null || !Uri.TryCreate(key, UriKind.Absolute, out var uri) || !ctx.InScope(uri)) continue;
                if (!sitemapKeys.Contains(key)) crawlOnly.Add(key);
            }
        }

        var state = ctx.CrawlDataAvailable ? SitemapComparisonStates.Available : SitemapComparisonStates.Unavailable;
        return new SitemapComparisonStats(state, unique.Count,
            unique.Count(u => u.ValidationStatus == SitemapValidationStatuses.Valid),
            unique.Count(u => u.ValidationStatus == SitemapValidationStatuses.Warning),
            unique.Count(u => u.ValidationStatus == SitemapValidationStatuses.Invalid),
            unique.Count(u => u.IsFoundInCrawl == true), unique.Count(u => u.IsFoundInCrawl == false), crawlOnly.Count,
            unique.Count(u => u.CanonicalMatch == SitemapCanonicalStatuses.Conflict), unique.Count(u => u.IsIndexable == false));
    }

    /// <summary>A page the crawl fetched successfully and that is not a redirect source: the only pages that can be "crawl only".</summary>
    private static bool IsEvaluable(SitemapCrawlPage p)
    {
        if (p.CrawlStatus != (int)CrawlPageStatus.Fetched || p.StatusCode is not (>= 200 and < 300)) return false;
        var final = UrlNormalizer.NormalizeForCrawl(p.FinalUrl);
        return final is null || string.Equals(final, UrlNormalizer.NormalizeForCrawl(p.Url), StringComparison.Ordinal);
    }

    private static bool Contains(string? value, string token) => value is not null && value.Contains(token, StringComparison.OrdinalIgnoreCase);

    private static string? Truncate(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;
}
