using System.Security.Cryptography;
using System.Text;
using SpocOrbit.Platform.Application.Crawling;

namespace SpocOrbit.Platform.Application.Seo.Sitemap;

// BE-ON-008: pure, I/O-free inputs and contracts of the sitemap rule evaluation. These types do not implement the crawl-time IRule nor any other module's rule
// interface (each interface is auto-registered by its own assembly scan).

/// <summary>Persisted values of seo_sitemap_audits.sitemap_type (the V036 check allows Unknown, UrlSet, SitemapIndex).</summary>
public static class SitemapFileTypes
{
    public const string Unknown = "Unknown";
    public const string UrlSet = "UrlSet";
    public const string Index = "SitemapIndex";
}

/// <summary>Persisted values of seo_sitemap_audits.discovery_source.</summary>
public static class SitemapDiscoverySources
{
    public const string RobotsTxt = "RobotsTxt";
    public const string CommonLocation = "CommonLocation";
    public const string SitemapIndex = "SitemapIndex";
    public const string Manual = "Manual";
}

/// <summary>Persisted values of validation_status (files: Valid/Warning/Invalid/Failed; URLs: Valid/Warning/Invalid).</summary>
public static class SitemapValidationStatuses
{
    public const string Valid = "Valid";
    public const string Warning = "Warning";
    public const string Invalid = "Invalid";
    public const string Failed = "Failed";
}

/// <summary>Persisted values of seo_sitemap_urls.canonical_match_status.</summary>
public static class SitemapCanonicalStatuses
{
    public const string Match = "Match";
    public const string Conflict = "Conflict";
    public const string Unavailable = "Unavailable";
}

/// <summary>Persisted values of seo_sitemap_audits.audit_status (the V036 check) and seo_sitemap_runs.status.</summary>
public static class SitemapProcessingStatuses
{
    public const string Completed = "Completed";
    public const string CompletedWithErrors = "CompletedWithErrors";
    public const string Failed = "Failed";
    public const string Skipped = "Skipped";
}

/// <summary>Comparison states: "Unavailable" is reported when the audit has no crawled pages, instead of zero matches.</summary>
public static class SitemapComparisonStates
{
    public const string Available = "Available";
    public const string Unavailable = "Unavailable";
    public const string NotEvaluated = "NotEvaluated";
}

/// <summary>SHA-256 helpers for the URL hash columns (binary(32)); the hex form is used inside the OPENJSON batches.</summary>
public static class SitemapHash
{
    public static byte[] Bytes(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    public static string Hex(string value) => Convert.ToHexString(Bytes(value));
}

/// <summary>One crawled page of the audit with the facts the sitemap comparison needs (Dapper row and evaluator input).</summary>
public sealed class SitemapCrawlPage
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? FinalUrl { get; set; }
    public int CrawlStatus { get; set; }
    public int? StatusCode { get; set; }
    public DateTimeOffset? FetchedAt { get; set; }
    public int? ExtractionStatus { get; set; }
    public string? CanonicalUrl { get; set; }
    public string? RobotsMeta { get; set; }
    public string? XRobotsTag { get; set; }
}

/// <summary>One &lt;url&gt; of a sitemap with its parsed metadata and, after evaluation, the crawl comparison result.</summary>
public sealed class SitemapUrlEntry
{
    public string RawLoc { get; set; } = string.Empty;

    /// <summary>Normalized with <see cref="UrlNormalizer.NormalizeForCrawl"/>; null when the entry is not a usable http(s) URL.</summary>
    public string? Normalized { get; set; }

    /// <summary>Set (SM-002) when the URL is malformed or outside the website scope.</summary>
    public string? FormatError { get; set; }

    public string? LastModRaw { get; set; }
    public DateTimeOffset? LastModifiedAt { get; set; }
    public string? ChangeFrequency { get; set; }
    public decimal? Priority { get; set; }

    /// <summary>Invalid lastmod / changefreq / priority values (SM-011), one sentence each.</summary>
    public List<string> MetadataProblems { get; } = new();

    // ---- evaluation results ----
    public bool IsDuplicate { get; set; }
    public string ValidationStatus { get; set; } = SitemapValidationStatuses.Valid;
    public int IssueCount { get; set; }
    public string? CanonicalUrl { get; set; }
    public string CanonicalMatch { get; set; } = SitemapCanonicalStatuses.Unavailable;
    public int? CrawlStatusCode { get; set; }

    /// <summary>True Indexable, false Noindex, null Unknown (no crawl or no extracted page facts).</summary>
    public bool? IsIndexable { get; set; }

    /// <summary>Null when the audit has no crawl data (unknown, not "missing").</summary>
    public bool? IsFoundInCrawl { get; set; }

    public DateTimeOffset? LastCrawledAt { get; set; }
    public string? Message { get; set; }

    /// <summary>Key of the per-sitemap unique index: the normalized URL, or the trimmed raw value when it could not be normalized.</summary>
    public string HashKey => Normalized ?? RawLoc.Trim();
}

/// <summary>A child reference (or robots.txt declaration) that could not be used: invalid, out of scope, circular, too deep or unreachable (SM-009).</summary>
public sealed record SitemapChildProblem(string Reference, string Reason);

/// <summary>One discovered sitemap file with its download outcome, parse outcome and URL entries.</summary>
public sealed class SitemapFileRecord
{
    public Guid Id { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? ParentKey { get; set; }
    public string? ParentUrl { get; set; }
    public string Type { get; set; } = SitemapFileTypes.UrlSet;
    public string DiscoverySource { get; set; } = SitemapDiscoverySources.CommonLocation;
    public int Depth { get; set; }
    public DateTimeOffset DiscoveredAt { get; set; }

    public int? HttpStatus { get; set; }
    public string? ContentType { get; set; }
    public long? Bytes { get; set; }

    /// <summary>Download failed (HTTP error, timeout, network, oversized, redirected out of scope) or the file was skipped by policy.</summary>
    public bool FetchFailed { get; set; }

    public string? FetchError { get; set; }
    public string? ParseError { get; set; }
    public int? ErrorLine { get; set; }
    public int? ErrorColumn { get; set; }
    public List<string> Warnings { get; } = new();
    /// <summary>Design gap 7: the downloaded text, cut at <c>MaxStoredSourceChars</c>; null when nothing was downloaded or storing is off.</summary>
    public string? SourceText { get; set; }
    public bool SourceTruncated { get; set; }
    public List<SitemapUrlEntry> Entries { get; } = new();

    /// <summary>Raw &lt;loc&gt; values of a sitemap index, validated and expanded by the service (SM-009 for unusable ones).</summary>
    public List<string> ChildReferences { get; } = new();

    public List<SitemapChildProblem> ChildProblems { get; } = new();

    /// <summary>False for a common-location probe that found nothing (a missing /sitemap.xml is normal and is not stored).</summary>
    public bool Recorded { get; set; } = true;

    public string ValidationStatus { get; set; } = SitemapValidationStatuses.Valid;
}

/// <summary>Everything one evaluation needs. Built once per audit; the evaluator reads it and only updates the entries.</summary>
public sealed class SitemapAuditContext
{
    public SitemapAuditContext(Uri site, string robotsUrl, IReadOnlyList<SitemapFileRecord> files, IReadOnlyList<SitemapCrawlPage> pages, RobotsPolicy robots,
        bool robotsAvailable, IReadOnlyList<SitemapChildProblem> robotsProblems, Func<Uri, bool> inScope)
    {
        Site = site;
        RobotsUrl = robotsUrl;
        Files = files;
        Pages = pages;
        Robots = robots;
        RobotsAvailable = robotsAvailable;
        RobotsProblems = robotsProblems;
        InScope = inScope;
    }

    public Uri Site { get; }
    public string RobotsUrl { get; }
    public IReadOnlyList<SitemapFileRecord> Files { get; }
    public IReadOnlyList<SitemapCrawlPage> Pages { get; }
    public RobotsPolicy Robots { get; }

    /// <summary>False when robots.txt could not be read; SM-008 is then not evaluated (an unreadable robots.txt is not a conflict).</summary>
    public bool RobotsAvailable { get; }

    /// <summary>robots.txt declarations that could not be used.</summary>
    public IReadOnlyList<SitemapChildProblem> RobotsProblems { get; }

    public Func<Uri, bool> InScope { get; }

    /// <summary>False when the audit has no crawled pages; the comparison is then reported as unavailable instead of as zero matches.</summary>
    public bool CrawlDataAvailable => Pages.Count > 0;
}

/// <summary>A rule hit. <see cref="Url"/> is the affected URL (or sitemap), <see cref="Key"/> separates hits of one rule on one URL (sitemap file URL or reference).</summary>
public sealed record SitemapFinding(string RuleCode, string Url, string? NormalizedUrl, string SitemapUrl, Guid? SitemapId, string Evidence, string Key,
    SitemapUrlEntry? Entry, SitemapFileRecord? File);

/// <summary>Sitemap versus crawl metrics (all computed over the unique sitemap URLs of one audit).</summary>
public sealed record SitemapComparisonStats(string State, int TotalSitemapUrls, int ValidUrls, int WarningUrls, int ErrorUrls, int MatchedWithCrawl, int SitemapOnly,
    int CrawlOnly, int CanonicalConflicts, int NoindexUrls);

/// <summary>Findings plus the comparison metrics of one audit.</summary>
public sealed record SitemapEvaluation(IReadOnlyList<SitemapFinding> Findings, SitemapComparisonStats Comparison);

/// <summary>Static, versioned rule definition. Severity is the effective one (code default, optionally overridden by options).</summary>
public sealed record SitemapRuleDefinition(string RuleCode, string RuleName, SpocOrbit.Platform.Domain.Enum.SeoSeverity Severity, string RuleVersion, string Description,
    string Recommendation);
