using SpocOrbit.Platform.Application.Core;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Models.Problems;

/// <summary>Dashboard filters — every field optional (no filter = include everything).
/// <paramref name="Search"/> matches against URL, description and rule code.</summary>
public sealed record ProblemFilters(
    Guid? WebsiteId,
    ProblemSource? Source,
    string? Category,
    ProblemSeverity? Severity,
    ProblemStatus? Status,
    string? Search,
    // ---- BE-PROB-001 (all optional, so existing callers are unaffected) ----
    IReadOnlyList<Guid>? WebsiteIds = null,
    IReadOnlyList<ProblemSource>? Sources = null,
    IReadOnlyList<ProblemSeverity>? Severities = null,
    /// <summary>Change statuses to include. Empty/null = the "current problems" view (everything except Resolved).</summary>
    IReadOnlyList<string>? Changes = null,
    /// <summary>Workflow (FindingStatus) values. Distinct from <see cref="Status"/>, which is the derived dashboard status.</summary>
    IReadOnlyList<FindingStatus>? WorkflowStatuses = null,
    IReadOnlyList<string>? RuleCodes = null,
    string? ReviewType = null,
    string? Sort = null,
    /// <summary>Rule codes whose title matched the search text (resolved in memory by the service).</summary>
    IReadOnlyList<string>? TitleRuleCodes = null);

// ---- Persistence row (Dapper) — one row per finding, from the seo_findings/a11y_findings union ----

public class ProblemRow
{
    public Guid Id { get; set; }
    public string Source { get; set; } = string.Empty; // "Seo" | "Accessibility"
    public Guid WebsiteId { get; set; }
    public string WebsiteName { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int Severity { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Status { get; set; }
    public int ProblemStatus { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
    /// <summary>Retained for compatibility; the list now gets its (capped) total from a separate count query.</summary>
    public long TotalCount { get; set; }
    // BE-PROB-001. ChangeStatus is null for findings that have not been classified yet.
    public string? ChangeStatus { get; set; }
    public int ConsecutiveCrawls { get; set; } = 1;
    public string ReviewType { get; set; } = "Automated";
    public int Occurrences { get; set; } = 1;
}

/// <summary>Detail row — everything in <see cref="ProblemRow"/> plus the source-specific fields
/// (accessibility only: selector/help URL/impact/manual-review; null/false for SEO problems).</summary>
public sealed class ProblemDetailRow : ProblemRow
{
    public string? Evidence { get; set; }
    public string? Selector { get; set; }
    public string? HelpUrl { get; set; }
    public string? Impact { get; set; }
    public bool NeedsManualReview { get; set; }
    /// <summary>DG-FIX-002: the exact axe-core rule id this finding came from (null for SEO
    /// findings) — needed to re-scope verification to precisely the rule that was violated,
    /// since several axe rules can map onto the same platform rule code.</summary>
    public string? AxeRuleId { get; set; }
    /// <summary>BE-PROB-001: identity across crawls (used for the detail history).</summary>
    public string Fingerprint { get; set; } = string.Empty;
    /// <summary>Structured a11y evidence (schemaVersion 1); null for SEO findings and older rows.</summary>
    public string? EvidenceJson { get; set; }
    public bool IsCurrent { get; set; }
}

public sealed class ProblemSummaryRow
{
    public int Total { get; set; }
    public int New { get; set; }
    public int Confirmed { get; set; }
    public int Regressed { get; set; }
    public int Resolved { get; set; }
    public int Ignored { get; set; }
    public int Errors { get; set; }
    public int Warnings { get; set; }
    public int Infos { get; set; }
}

// ---- API DTOs ----

public sealed record ProblemDto(
    Guid Id,
    string Source,
    Guid WebsiteId,
    string WebsiteName,
    string RuleCode,
    string Category,
    string Severity,
    string Url,
    string Description,
    string Status,
    string ProblemStatus,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    // BE-PROB-001 additions (trailing + defaulted so existing constructions keep compiling).
    string? ChangeStatus = null,
    string ReviewType = "Automated",
    int Occurrences = 1,
    int ConsecutiveCrawls = 1);

public sealed record ProblemDetailDto(
    Guid Id,
    string Source,
    Guid WebsiteId,
    string WebsiteName,
    string RuleCode,
    string Category,
    string Severity,
    string Url,
    string Description,
    string Status,
    string ProblemStatus,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    string? Evidence,
    string? Selector,
    string? HelpUrl,
    string? Impact,
    bool NeedsManualReview,
    // BE-PROB-001 additions (trailing + defaulted so existing constructions keep compiling).
    string? ChangeStatus = null,
    string? ChangeExplanation = null,
    string ReviewType = "Automated",
    int Occurrences = 1,
    int ConsecutiveCrawls = 1,
    bool IsCurrent = true,
    ProblemRuleInfoDto? Rule = null,
    string? EvidenceType = null,
    string? EvidenceJson = null,
    IReadOnlyList<ProblemHistoryPointDto>? History = null,
    ProblemGuidanceDto? Guidance = null,
    string? Disclaimer = null);

public sealed record ProblemRuleInfoDto(string RuleCode, string Title, string Description, IReadOnlyList<string> Tags);

/// <summary>One of the website's last classified crawls: Detected | NotDetected | NotChecked.</summary>
public sealed record ProblemHistoryPointDto(Guid CrawlJobId, DateTimeOffset CompletedAt, string Detected);

public sealed record GuidanceLinkDto(string Title, string Url);

public sealed record ProblemGuidanceDto(IReadOnlyList<GuidanceLinkDto> Links, string? FixGuidanceKey, bool FixCenterAvailable);

public sealed class ProblemHistoryRow
{
    public Guid CrawlJobId { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
    public string Detected { get; set; } = "NotDetected";
}

// ---- Organization overview (GET problems/summary) — honours the list filters, cached per org + filter set ----

public sealed class ProblemOverviewGroupRow
{
    public int Severity { get; set; }
    public string Source { get; set; } = string.Empty;
    public string? ChangeStatus { get; set; }
    public string ReviewType { get; set; } = "Automated";
    public int ProblemCount { get; set; }
}

public sealed class ProblemWebsiteCountRow
{
    public Guid WebsiteId { get; set; }
    public string WebsiteName { get; set; } = string.Empty;
    public int Errors { get; set; }
    public int Warnings { get; set; }
    public int Total { get; set; }
}

public sealed class ProblemWebsiteScanRow
{
    public Guid WebsiteId { get; set; }
    public DateTimeOffset? LastCompletedAt { get; set; }
}

public sealed record WebsiteProblemCountDto(Guid WebsiteId, string WebsiteName, int Errors, int Warnings, int Total);

public sealed record ProblemOverviewDto(
    int CurrentProblemCount,
    IReadOnlyDictionary<string, int> BySeverity,
    IReadOnlyDictionary<string, int> ByCategory,
    IReadOnlyDictionary<string, int> ByChange,
    int NeedsReviewCount,
    IReadOnlyList<WebsiteProblemCountDto> TopWebsites,
    int WebsitesWithProblems,
    int WebsitesScanned,
    int WebsitesNeverScanned,
    DateTimeOffset? LastScanCompletedAt,
    IReadOnlyList<string> Disclaimers,
    DateTimeOffset GeneratedAt);

// ---- Filter options (GET problems/filters) ----

public sealed record WebsiteOptionDto(Guid WebsiteId, string Name, bool IsArchived);
public sealed record OptionDto(string Value, string Label);
public sealed record RuleOptionDto(string RuleCode, string Title, string Category);

public sealed record ProblemFilterOptionsDto(
    IReadOnlyList<WebsiteOptionDto> Websites,
    IReadOnlyList<OptionDto> Categories,
    IReadOnlyList<OptionDto> Severities,
    IReadOnlyList<OptionDto> ChangeStatuses,
    IReadOnlyList<OptionDto> Statuses,
    IReadOnlyList<RuleOptionDto> Rules);

public sealed record ProblemSummaryDto(
    int Total, int New, int Confirmed, int Regressed, int Resolved, int Ignored,
    int Errors, int Warnings, int Infos,
    /// <summary>BE-FIX-002: problems that passed a verification (workflow Resolved). Same number as <c>Resolved</c>, named for what it means.</summary>
    int VerifiedFixedCount = 0);

public sealed record ProblemDashboardResponse(ProblemSummaryDto Summary, PagedResult<ProblemDto> Page,
    bool TotalCountCapped = false);

public sealed record ProblemOverviewRows(
    IReadOnlyList<ProblemOverviewGroupRow> Groups,
    IReadOnlyList<ProblemWebsiteCountRow> TopWebsites,
    IReadOnlyList<ProblemWebsiteScanRow> Websites,
    int WebsitesWithProblems);

/// <summary>A rule code seen on the organization's findings (SEO titles are not catalogued, so Title = code).</summary>
public sealed class ProblemRuleCodeRow
{
    public string Source { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
}
