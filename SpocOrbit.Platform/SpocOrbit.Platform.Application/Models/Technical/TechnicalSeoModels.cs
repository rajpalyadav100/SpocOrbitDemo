using System.Text.Json;

namespace SpocOrbit.Platform.Application.Models.Technical;

// ---- DG-ON-004 DTOs (camelCase JSON, string enums). "audit" == crawl job. ----
// Field names follow the frontend contract in SpocOrbit-web (src/types/technicalSeo.ts); extra fields are additive.

/// <summary>Effective rule for the caller's organization: the global definition merged with the organization's override.
/// <see cref="CurrentSeverity"/> is the effective severity, <see cref="DefaultSeverity"/> the definition's.</summary>
public sealed record TechnicalRuleDto(string Code, string Name, string Category, string Description, string DefaultSeverity,
    string CurrentSeverity, string Version, bool Enabled, JsonElement? Configuration, string RecommendationTemplate, bool IsCustomized);

/// <summary>Result of an evaluation run. <see cref="Status"/> is "Completed"; <see cref="FailedRules"/> lists rules that threw or could
/// not be persisted (the rest still ran). <see cref="AlreadyEvaluated"/> is true when an existing evaluation was returned.</summary>
public sealed record TechnicalEvaluationResultDto(Guid AuditId, string Status, string Message, int RulesEvaluated, int PagesAnalyzed,
    int TotalIssues, int Errors, int Warnings, int Info, int IndexabilityScore, IReadOnlyList<string> FailedRules, DateTimeOffset CompletedAt,
    bool AlreadyEvaluated)
{
    /// <summary>Same value as <see cref="AuditId"/>, named as in the story's API example.</summary>
    public Guid CrawlJobId => AuditId;
}

/// <summary>One rule's outcome for an audit (aggregate over pages). <see cref="Status"/> is "Open" when pages are affected, otherwise
/// "Resolved" (no open issue for this rule in the audit).</summary>
public sealed record TechnicalFindingDto(Guid Id, string RuleCode, string RuleName, string RuleVersion, string Category, string Severity,
    int AffectedPages, string Status, string? Evidence, string Recommendation);

public sealed record TechnicalCategoryCountDto(string Category, int Count);

/// <summary>One indexability class. Robots.txt blocks are a class of their own and are never merged into Noindex.</summary>
public sealed record TechnicalIndexabilityCountDto(string Type, int Pages, double Percentage);

/// <summary>A recent audit run. <see cref="Scope"/> is "Full site" (the crawler does not record a narrower scope).</summary>
public sealed record TechnicalRunDto(Guid AuditId, DateTimeOffset StartedAt, DateTimeOffset? CompletedAt, string Scope, int Pages, int Issues,
    string Status);

public sealed record TechnicalTrendPointDto(Guid AuditId, DateTimeOffset At, int TotalIssues, int Errors, int Warnings, int Info);

/// <summary><see cref="Status"/> is "NotEvaluated" when no evaluation exists for the selection; counts are then zero and
/// <see cref="IndexabilityScore"/> is null (never shown as "evaluated with zero issues"). The score is a SpocOrbit heuristic.
/// <see cref="Changes"/> is the percentage change versus the previous evaluated audit (only metrics with a non-zero previous value).</summary>
public sealed record TechnicalSummaryDto(Guid WebsiteId, Guid? AuditId, string Status, int EnabledRules, int RulesEvaluated, int PagesAnalyzed,
    int TotalIssues, int Errors, int Warnings, int Info, int? IndexabilityScore, string IndexabilityScoreNote,
    IReadOnlyDictionary<string, double>? Changes, IReadOnlyList<TechnicalCategoryCountDto> Categories,
    IReadOnlyList<TechnicalIndexabilityCountDto> Indexability, IReadOnlyList<string> FailedRules, IReadOnlyList<TechnicalRunDto> RecentAudits,
    IReadOnlyList<TechnicalTrendPointDto> Trend, DateTimeOffset? EvaluatedAt);

// ---- page-level analysis tabs (one row shape per tab) ----

/// <summary><see cref="Indexability"/> is the class; <see cref="Source"/> and <see cref="Evidence"/> record where the decision came from.</summary>
public sealed record TechnicalIndexabilityRowDto(Guid CrawlPageId, string Url, string Indexability, string Source, string Evidence, string? Robots,
    string? Canonical, int? StatusCode);

/// <summary><see cref="Status"/> is Valid (self-referencing), Missing, Invalid, or Warning (different page, failing or redirecting target).</summary>
public sealed record TechnicalCanonicalRowDto(Guid CrawlPageId, string Url, string? CanonicalUrl, string Status, string? Issue);

/// <summary><see cref="RedirectType"/> is null: the crawler stores the chain, not each hop's status code (301 vs 302).
/// <see cref="Status"/> is Valid, Warning (chain, out of scope) or Error (loop, broken destination).</summary>
public sealed record TechnicalRedirectRowDto(Guid CrawlPageId, string SourceUrl, string? TargetUrl, int? RedirectType, int Hops, string Status,
    string Detail);

/// <summary>Page-level directives only (meta robots, X-Robots-Tag). <see cref="Status"/> is Blocked when the page carries noindex.
/// robots.txt crawl restrictions are reported separately as an indexability class.</summary>
public sealed record TechnicalRobotsRowDto(Guid CrawlPageId, string Url, string? RobotsMeta, string? XRobotsTag, string Status);

/// <summary>A header that was not captured is null; <see cref="ExtractionStatus"/> tells that apart from a failed extraction.</summary>
public sealed record TechnicalResponseHeaderRowDto(Guid CrawlPageId, string Url, string? FinalUrl, int? StatusCode, string? ContentType,
    long? ContentLength, string? CacheControl, string ExtractionStatus);

// ---- stored evaluation snapshot (seo_technical_evaluations.results_json) ----

public sealed record TechnicalRuleResult(string RuleCode, string RuleName, string RuleVersion, string Category, string Severity,
    int AffectedPages, string Status, string? Evidence, string Recommendation);

public sealed record TechnicalEvaluationResults(IReadOnlyList<TechnicalRuleResult> Rules, IReadOnlyList<TechnicalCategoryCountDto> Categories,
    IReadOnlyList<TechnicalIndexabilityCountDto> Indexability, IReadOnlyList<string> FailedRules);

// ---- Dapper rows ----

public sealed class TechnicalRuleRow
{
    public string RuleCode { get; set; } = string.Empty;
    public string RuleName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int DefaultSeverity { get; set; }
    public string RuleVersion { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public string? ConfigurationJson { get; set; }
    public string RecommendationTemplate { get; set; } = string.Empty;
}

public sealed class TechnicalRuleOverrideRow
{
    public string RuleCode { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public int? Severity { get; set; }
    public string? ConfigurationJson { get; set; }
}

/// <summary>A crawl page joined with its (optional) normalized facts. Skipped/failed pages have no facts (<see cref="ExtractionStatus"/> null).</summary>
public sealed class TechnicalPageRow
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? FinalUrl { get; set; }
    public int CrawlStatus { get; set; }
    public int? StatusCode { get; set; }
    public string? ContentType { get; set; }
    public long? ResponseBytes { get; set; }
    public string? SkippedReason { get; set; }
    public string? RedirectChainJson { get; set; }
    public int? ExtractionStatus { get; set; }
    public string? PageTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? CanonicalUrl { get; set; }
    public string? RobotsMeta { get; set; }
    public string? XRobotsTag { get; set; }
    public string? HeadingsJson { get; set; }
    public string? ImagesJson { get; set; }
    public string? LinksJson { get; set; }
    public string? ResponseHeadersJson { get; set; }

    /// <summary>GAP-08: <c>[{hreflang,url}]</c> from SEO_PageFacts (TECH-011).</summary>
    public string? HreflangJson { get; set; }

    /// <summary>GAP-08: http:// resource URLs from SEO_PageFacts (TECH-013); null for pages extracted before extractor 1.3.0.</summary>
    public string? InsecureResourcesJson { get; set; }

    /// <summary>GAP-35: how the crawler found the URL (<c>crawl_pages.discovery_source</c>); the Homepage row is where TECH-014 starts counting clicks.</summary>
    public string? DiscoverySource { get; set; }
}

public sealed class TechnicalEvaluationRow
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public string RuleSetVersion { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int RulesEvaluated { get; set; }
    public int PagesAnalyzed { get; set; }
    public int Errors { get; set; }
    public int Warnings { get; set; }
    public int Info { get; set; }
    public int IndexabilityScore { get; set; }
    public string ResultsJson { get; set; } = "{}";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
}

/// <summary>Validated filter and sort for the findings list. SortBy: ruleCode, category, severity, affectedPages (null = severity then affected pages).</summary>
public sealed record TechnicalFindingFilter(string? Search, string? Severity, string? Category, string? Status, string? RuleCode,
    string? SortBy = null, bool Descending = false);

/// <summary>The five page-level analysis tabs.</summary>
public static class TechnicalAnalysisKinds
{
    public const string Indexability = "indexability";
    public const string Canonicals = "canonicals";
    public const string Redirects = "redirects";
    public const string Robots = "robots";
    public const string ResponseHeaders = "response-headers";

    public static readonly IReadOnlyList<string> All = new[] { Indexability, Canonicals, Redirects, Robots, ResponseHeaders };
}

// ---- GAP-05: CSV export ----

/// <summary>GAP-05: a streamed CSV. The writer runs after the response starts, so ownership is proven before this is returned.</summary>
public sealed record TechnicalExportDto(string FileName, Func<Stream, CancellationToken, Task> WriteAsync);

/// <summary>GAP-05: exportable datasets. The analysis scopes use the same values as <see cref="TechnicalAnalysisKinds"/>.</summary>
public static class TechnicalExportScopes
{
    public const string Findings = "findings";
    public const string Indexability = TechnicalAnalysisKinds.Indexability;
    public const string Canonicals = TechnicalAnalysisKinds.Canonicals;
    public const string Redirects = TechnicalAnalysisKinds.Redirects;

    public static readonly IReadOnlyList<string> All = new[] { Findings, Indexability, Canonicals, Redirects };
}
