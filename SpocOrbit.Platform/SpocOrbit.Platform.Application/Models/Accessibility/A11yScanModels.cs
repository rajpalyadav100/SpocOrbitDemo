using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Models.Accessibility;

// ---- Scan inputs/outputs (BE-A11Y-001) ----

/// <summary>What the renderer is told to do for one axe run.</summary>
public sealed record AxeRunOptions(
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> DisabledRuleIds,
    bool IncludeIncomplete,
    TimeSpan Timeout,
    string ExpectedVersion);

/// <summary>A sanitized, mapped finding ready to persist: one per (website, page URL, rule code, review type).</summary>
public sealed record A11yFindingDraft(
    string AxeRuleId,
    string PlatformRuleCode,
    int? Impact,
    int Severity,
    string Url,
    string? Selector,
    string? Evidence,
    string Description,
    string? HelpUrl,
    bool NeedsManualReview,
    string ReviewType,
    string Tags,
    int ElementCount,
    string EvidenceJson,
    string Fingerprint);

// ---- Rule mapping (accessibility_rules) ----

public sealed class AccessibilityRuleRow
{
    public string AxeRuleId { get; set; } = string.Empty;
    public string PlatformRuleCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? DefaultSeverity { get; set; }
    public string WcagCriteria { get; set; } = "[]";
    public string? WcagLevel { get; set; }
    public string? Principle { get; set; }
    public bool IsBestPractice { get; set; }
    public bool AlwaysManualReview { get; set; }
    public bool IsEnabled { get; set; }
    public string? HelpUrl { get; set; }
    public string? FixGuidanceKey { get; set; }
}

public sealed record AccessibilityRuleInfo(
    string AxeRuleId,
    string PlatformRuleCode,
    string Title,
    string Description,
    A11ySeverity? DefaultSeverity,
    IReadOnlyList<string> WcagCriteria,
    string? WcagLevel,
    string? Principle,
    bool IsBestPractice,
    bool AlwaysManualReview,
    bool IsEnabled,
    string? HelpUrl,
    string? FixGuidanceKey);

// ---- Query inputs ----

public sealed record A11yFindingFilter(
    Guid? CrawlJobId,
    A11ySeverity? Severity,
    FindingStatus? Status,
    bool? NeedsManualReview,
    string? ReviewType,
    string? RuleCode,
    string? Url,
    string? WcagLevel,
    string? Principle,
    string? Sort);

// ---- Aggregate rows (Dapper) ----

public sealed class A11ySummaryGroupRow
{
    public int Severity { get; set; }
    public string ReviewType { get; set; } = "Automated";
    public string? Principle { get; set; }
    public string? WcagLevel { get; set; }
    public bool IsBestPractice { get; set; }
    public int FindingCount { get; set; }
    public int ElementCount { get; set; }
}

public sealed class A11yTopRuleRow
{
    public string PlatformRuleCode { get; set; } = string.Empty;
    public string? Title { get; set; }
    public int FindingCount { get; set; }
    public int ElementCount { get; set; }
}

public sealed class A11yPageStatusCountRow
{
    public string A11yStatus { get; set; } = string.Empty;
    public int PageCount { get; set; }
}

public sealed class A11yScanMetaRow
{
    public DateTimeOffset? ScannedAt { get; set; }
    public string? AxeVersion { get; set; }
}

public sealed class A11yPageRow
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string A11yStatus { get; set; } = string.Empty;
    public int? DurationMs { get; set; }
    public int? ViolationCount { get; set; }
    public int? IncompleteCount { get; set; }
    public string? ErrorCode { get; set; }
    public DateTimeOffset? ScannedAt { get; set; }
}

// ---- API DTOs (BE-A11Y-001). No field is named or valued as a compliance/certification/score claim. ----

public sealed record A11yEntitlementDto(bool Enabled, string? UpgradeFeatureCode);

public sealed record A11yTopRuleDto(string RuleCode, string Title, int FindingCount, int ElementCount);

public sealed record AccessibilitySummaryDto(
    Guid WebsiteId,
    Guid? CrawlJobId,
    DateTimeOffset? ScannedAtUtc,
    string? AxeVersion,
    A11yEntitlementDto Entitlement,
    int PagesScanned,
    int PagesFailed,
    int PagesSkipped,
    int AutomatedIssueCount,
    int NeedsReviewCount,
    int AffectedElementCount,
    IReadOnlyDictionary<string, int> BySeverity,
    IReadOnlyDictionary<string, int> ByPrinciple,
    IReadOnlyDictionary<string, int> ByWcagLevel,
    IReadOnlyList<A11yTopRuleDto> TopRules,
    string Disclaimer);

public sealed record A11yRuleInfoDto(
    string RuleCode,
    string AxeRuleId,
    string Title,
    string Description,
    IReadOnlyList<string> WcagCriteria,
    string? WcagLevel,
    string? Principle,
    bool IsBestPractice);

public sealed record A11yAffectedElementDto(IReadOnlyList<string> Target, string Html, string? FailureSummary);

public sealed record A11yWcagLinkDto(string Criterion, string Title, string Url);

public sealed record A11yGuidanceDto(string? HelpUrl, IReadOnlyList<A11yWcagLinkDto> WcagLinks, string? FixGuidanceKey, bool FixCenterAvailable);

public sealed record A11yFindingDetailDto(
    Guid FindingId,
    Guid WebsiteId,
    Guid? CrawlJobId,
    string Url,
    string Severity,
    string ReviewType,
    string Status,
    A11yRuleInfoDto Rule,
    int ElementCount,
    bool ElementsTruncated,
    IReadOnlyList<A11yAffectedElementDto> Elements,
    string? AxeVersion,
    DateTimeOffset DetectedAtUtc,
    A11yGuidanceDto Guidance,
    string Disclaimer);

public sealed record AccessibilityRuleDto(
    string RuleCode,
    IReadOnlyList<string> AxeRuleIds,
    string Title,
    string Description,
    IReadOnlyList<string> WcagCriteria,
    string? WcagLevel,
    string? Principle,
    bool IsBestPractice,
    bool AlwaysManualReview,
    bool IsEnabled,
    string? HelpUrl);

public sealed record A11yScannedPageDto(
    Guid CrawlPageId,
    string Url,
    string A11yStatus,
    int? DurationMs,
    int AutomatedIssueCount,
    int NeedsReviewCount,
    string? ErrorCode,
    DateTimeOffset? ScannedAtUtc);

public sealed record A11yScannedPagesResponse(IReadOnlyList<A11yScannedPageDto> Items, int Page, int PageSize, long TotalCount);
