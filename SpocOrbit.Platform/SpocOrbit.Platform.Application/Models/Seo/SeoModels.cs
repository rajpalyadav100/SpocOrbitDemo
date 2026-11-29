using SpocOrbit.Platform.Application.Models.Crawl;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Models.Seo;

/// <summary>A normalized SEO rule result before persistence.</summary>
public sealed record RuleFinding(
    string RuleCode,
    SeoCategory Category,
    SeoSeverity Severity,
    string Url,
    string? Evidence,
    string Description);

/// <summary>Per-page input the SEO rules evaluate (pure — no I/O).</summary>
public sealed record SeoPageContext(
    string RequestedUrl,
    string FinalUrl,
    int? StatusCode,
    string? Html,
    Uri Root);

// ---- API DTOs ----
public sealed record SeoFindingDto(
    Guid Id,
    string RuleCode,
    string Category,
    string Severity,
    string Url,
    string? Evidence,
    string Description,
    string Status,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt);

public sealed record SeoFindingSummary(int Total, int Errors, int Warnings, int Infos);

public sealed record SeoFindingsResponse(SeoFindingSummary Summary, IReadOnlyList<SeoFindingDto> Findings);

// ---- On-Page SEO overview (DG-ON-001-BE) ----

/// <summary>Website identity shown by the On-Page SEO website selector.</summary>
public sealed record SeoOverviewWebsiteDto(Guid Id, string Name, string Url, string VerificationStatus);

/// <summary>Current-finding counts. <see cref="TotalIssues"/> is always Errors + Warnings + Info.</summary>
public sealed record SeoOverviewSummaryDto(int PagesCrawled, int Errors, int Warnings, int Info, int TotalIssues);

/// <summary>A rule with current findings; <see cref="PagesAffected"/> counts distinct URLs.
/// <see cref="PercentageOfPages"/> is null when the crawl recorded no pages.</summary>
public sealed record SeoTopIssueDto(string RuleCode, string Category, string Severity, int PagesAffected, double? PercentageOfPages);

public sealed record SeoTopPageDto(string Url, int IssueCount);

/// <summary>Overview payload. <see cref="LatestCrawl"/> is the requested crawl, else the newest Completed crawl, else the newest
/// crawl of any status (null when never crawled). <see cref="Summary"/> and the lists are only populated for a Completed crawl,
/// so a missing or unfinished crawl is never shown as "completed with zero issues". Findings are website-wide current findings
/// (a finding's crawl_job_id is overwritten on re-detection), not a per-crawl snapshot.</summary>
public sealed record SeoOverviewDto(
    SeoOverviewWebsiteDto Website,
    CrawlJobDto? LatestCrawl,
    SeoOverviewSummaryDto? Summary,
    IReadOnlyList<SeoTopIssueDto> TopIssues,
    IReadOnlyList<SeoTopPageDto> TopAffectedPages,
    IReadOnlyList<SeoFindingDto> RecentIssues);

// ---- AI copy suggestion (DG-SEO-002) ----

/// <summary>What we send the copy assistant: the live page's current state, so the suggestion is
/// grounded in what's actually on the page rather than generic advice.</summary>
public sealed record SeoCopySuggestionRequest(
    string RuleCode,
    string Url,
    string? CurrentTitle,
    string? CurrentMetaDescription,
    string? H1,
    string? ContentExcerpt,
    IReadOnlyList<string>? ImagesMissingAlt = null,
    string? IssueDescription = null,
    string? Evidence = null);

public sealed record SeoAltTextSuggestion(string ImageUrl, string SuggestedAlt);

/// <summary>
/// The copy fields (title, meta description, H1, JSON-LD, alt texts) are filled only for the rules they fix.
/// <see cref="HowToFix"/> (page-specific steps) and <see cref="CodeSnippet"/> (ready-to-paste markup, when the fix is markup)
/// are filled for any SEO rule, so every finding gets a suggestion.
/// </summary>
public sealed record SeoCopySuggestionDto(
    string? SuggestedTitle,
    string? SuggestedMetaDescription,
    string Rationale,
    string? SuggestedH1 = null,
    string? SuggestedJsonLd = null,
    IReadOnlyList<SeoAltTextSuggestion>? SuggestedAltTexts = null,
    IReadOnlyList<string>? HowToFix = null,
    string? CodeSnippet = null);

// ---- Dapper rows ----
public sealed class SeoSeverityCountRow
{
    public int Severity { get; set; }
    public int FindingCount { get; set; }
}

public sealed class SeoTopRuleRow
{
    public string RuleCode { get; set; } = string.Empty;
    public int Category { get; set; }
    public int Severity { get; set; }
    public int PagesAffected { get; set; }
}

public sealed class SeoTopPageRow
{
    public string Url { get; set; } = string.Empty;
    public int IssueCount { get; set; }
}

public sealed class SeoFindingRow
{
    public Guid Id { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public int Category { get; set; }
    public int Severity { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? Evidence { get; set; }
    public string Description { get; set; } = string.Empty;
    public int Status { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
}
