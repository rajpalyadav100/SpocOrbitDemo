using SpocOrbit.Platform.Application.Models.Performance;
using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Models.OnPageReports;

// DG-ON-014 Flow 1: On-Page SEO report configuration, generation, preview and history.

/// <summary>Allow-lists and limits shared by the validators, the catalog and the repository (unknown values never reach SQL).</summary>
public static class OnPageReportRules
{
    public const int MaxNameLength = 150;
    public const int MaxIdempotencyKeyLength = 100;
    public const int MaxSearchLength = 200;
    public const int MaxPageScopeLength = 500;
    /// <summary>Rows included per section in a generated report or preview; larger audits are flagged as partial, never silently cut.</summary>
    public const int MaxSectionRows = 500;
    /// <summary>Upper bound of a stored report file (the file lives in the database).</summary>
    public const int MaxFileBytes = 10 * 1024 * 1024;
    public const int RetentionDays = 30;
    public const int MaxAttempts = 3;
    public const int ReportSchemaVersion = 1;

    public const string Available = "Available";
    public const string Partial = "Partial";
    public const string Unavailable = "Unavailable";

    public static readonly string[] Severities = { "Critical", "High", "Medium", "Low" };
    public static readonly string[] Statuses = Enum.GetNames<OnPageReportStatus>();
    public static readonly string[] SortFields = { "requested", "completed", "name", "status", "type" };

    /// <summary>The camelCase API key of a section (for example <c>technicalIssues</c>).</summary>
    public static string SectionKey(OnPageReportSection section)
    {
        var name = section.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    public static bool TryParseSection(string? key, out OnPageReportSection section)
    {
        foreach (var candidate in Enum.GetValues<OnPageReportSection>())
        {
            if (string.Equals(SectionKey(candidate), key?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                section = candidate;
                return true;
            }
        }
        section = default;
        return false;
    }

    public static bool TryParseType(string? value, out OnPageReportType type) =>
        System.Enum.TryParse(value?.Trim(), true, out type) && System.Enum.IsDefined(type);

    public static bool TryParseFormat(string? value, out OnPageReportFormat format) =>
        System.Enum.TryParse(value?.Trim(), true, out format) && System.Enum.IsDefined(format);
}

// ---- Dapper rows ----

public sealed class OnPageReportRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid AuditSnapshotId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string Name { get; set; } = "";
    public string ReportType { get; set; } = "";
    public string ExportFormat { get; set; } = "";
    public string ConfigJson { get; set; } = "{}";
    public string SectionsJson { get; set; } = "[]";
    public string Status { get; set; } = "Queued";
    public int ProgressPercent { get; set; }
    public string StatusHistoryJson { get; set; } = "[]";
    public string? IdempotencyKey { get; set; }
    public Guid RequestedBy { get; set; }
    public string? RequestedByName { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? Error { get; set; }
    public int AttemptCount { get; set; }
    public string? FileName { get; set; }
    public string? ContentType { get; set; }
    public long? SizeBytes { get; set; }
    public string? Checksum { get; set; }
    public bool HasFile { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Everything needed to insert a Queued report.</summary>
public sealed record NewOnPageReport(
    Guid Id, Guid OrganizationId, Guid WebsiteId, Guid AuditSnapshotId, Guid CrawlJobId, string Name, string ReportType, string ExportFormat,
    string ConfigJson, string SectionsJson, string? IdempotencyKey, Guid RequestedBy, DateTimeOffset RequestedAt, string StatusHistoryJson);

/// <summary>The generated file of a Completed report.</summary>
public sealed record OnPageReportFile(string FileName, string ContentType, byte[] Bytes, string Checksum);

// ---- configuration / contracts ----

/// <summary>The user-selected report configuration (F1.2). The organization is never part of it: it comes from the token.</summary>
public sealed record OnPageReportConfig(
    Guid WebsiteId, Guid AuditRunId, string Name, string ReportType, IReadOnlyList<string>? Sections, string Format,
    DateTimeOffset? DateFrom, DateTimeOffset? DateTo, string? PageScope, string? Severity, string? Category);

/// <summary>The normalized configuration stored on the report row.</summary>
public sealed record OnPageReportStoredConfig(
    int SchemaVersion, string ReportType, IReadOnlyList<string> Sections, string Format, DateTimeOffset? DateFrom, DateTimeOffset? DateTo,
    string? PageScope, string? Severity, string? Category);

public sealed record OnPageReportTypeDto(string Type, string Name, string Description, IReadOnlyList<string> Sections, IReadOnlyList<string> DefaultSections,
    IReadOnlyList<string> Formats);

public sealed record OnPageReportSectionOptionDto(string Key, string Name);

public sealed record OnPageReportConfigurationDto(
    bool Entitled, IReadOnlyList<OnPageReportSectionOptionDto> Sections, IReadOnlyList<string> Formats, IReadOnlyList<string> Severities,
    int MaxSectionRows, int RetentionDays);

public sealed record OnPageReportValidationDto(
    bool Valid, string ReportType, IReadOnlyList<string> Sections, string Format, Guid AuditRunId, Guid CrawlJobId, string RuleSetVersion,
    IReadOnlyList<string> Warnings);

public sealed record OnPageReportFileDto(string FileName, string ContentType, long SizeBytes, DateTimeOffset? ExpiresAt);

public sealed record OnPageReportDto(
    Guid Id, Guid WebsiteId, string Name, string ReportType, Guid AuditRunId, string Format, string Status, int ProgressPercent,
    DateTimeOffset RequestedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, Guid RequestedBy, string? RequestedByName,
    IReadOnlyList<string> Sections, OnPageReportFileDto? File, string? Error);

public sealed record OnPageReportStatusEntryDto(string Status, DateTimeOffset At, string? Note);

public sealed record OnPageReportStatusDto(
    Guid Id, string Status, int ProgressPercent, DateTimeOffset RequestedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, string? Error,
    int Attempts, IReadOnlyList<OnPageReportStatusEntryDto> History, int? EstimatedSeconds = null);

public sealed record OnPageReportListFilter(
    int Page, int PageSize, Guid? WebsiteId, string? Search, string? Status, string? ReportType, DateTimeOffset? From, DateTimeOffset? To,
    string? SortBy, string? SortDirection);

// ---- report data model (consumed by the preview endpoint and by the PDF/CSV writers) ----

/// <summary>One section of the report data model. Unavailable/Partial sections say why; missing metrics are null, never 0.</summary>
public sealed record OnPageReportSectionDto(string Key, string Name, string Status, string? Reason, int RowCount, int TotalRows, object? Data);

/// <summary>Audit context shared by every section (F1.4): audit id/date, crawl scope, rule-set version.</summary>
public sealed record OnPageReportAuditContextDto(
    Guid AuditRunId, Guid CrawlJobId, string AuditName, DateTimeOffset AuditDate, string RuleSetVersion, string CrawlScope, int PagesCrawled);

public sealed record OnPageReportDataDto(
    int SchemaVersion, Guid ReportId, string Name, string ReportType, string Format, string WebsiteName, string WebsiteUrl,
    OnPageReportAuditContextDto Audit, DateTimeOffset GeneratedAt, IReadOnlyList<OnPageReportSectionDto> Sections, bool IsPartial);

// ---- section payloads ----

public sealed record ReportSeverityCountsDto(int Critical, int High, int Medium, int Low);

public sealed record ReportSummaryDto(
    string WebsiteName, string WebsiteUrl, Guid AuditRunId, DateTimeOffset AuditDate, string CrawlScope, int PagesCrawled, int TotalIssues,
    ReportSeverityCountsDto Severity, decimal? OverallScore, IReadOnlyList<ReportCategoryScoreDto> CategoryScores, IReadOnlyList<ReportRecommendationDto> KeyRecommendations,
    IReadOnlyList<string> Limitations, decimal? PreviousOverallScore = null, decimal? ScoreChange = null, Guid? PreviousAuditRunId = null,
    IReadOnlyList<ReportSectionScoreDto>? SectionScores = null, string? ScoreMethod = null);

public sealed record ReportCategoryScoreDto(string Category, decimal? Score, int IssueCount);

/// <summary>A section score (0..100) with how it was derived; <see cref="Score"/> is null (unavailable) when the data needed does not exist.</summary>
public sealed record ReportSectionScoreDto(string Section, string Name, decimal? Score, string Basis);

public sealed record ReportRecommendationDto(string RuleCode, string? FixType, string? Confidence);

public sealed record ReportTechnicalIssueDto(
    Guid IssueId, string RuleCode, string Title, string? Description, string? Category, string Severity, string? AffectedPage, string? Evidence,
    string? RecommendedAction, string Status);

/// <summary><see cref="MissingMetadata"/> lists the absent elements ("None" when all are present, null when page facts were not extracted so it is unknown).</summary>
public sealed record ReportMetadataPageDto(string PageUrl, string? Title, string? CanonicalUrl, string Indexability, int IssueCount, string? MetaDescription, int? H1Count,
    string? MissingMetadata);
public sealed record ReportIssueRowDto(string RuleCode, string Title, string Category, string Severity, int AffectedPages, string? Evidence, string Recommendation);
public sealed record ReportMetadataDto(int PagesAnalyzed, int PagesWithTitle, int PagesWithMetaDescription, int PagesWithH1, int TotalIssues,
    IReadOnlyList<ReportMetadataPageDto> Pages, IReadOnlyList<ReportIssueRowDto> Issues);

public sealed record ReportContentPageDto(string PageUrl, int? WordCount, double? QualityScore, string PageType, int IssueCount, int? H1Count);
public sealed record ReportContentDto(int PagesAnalyzed, int ThinContentPages, double? ContentQualityScore, IReadOnlyList<ReportContentPageDto> Pages,
    IReadOnlyList<ReportIssueRowDto> Issues);

public sealed record ReportLinkDto(string SourceUrl, string TargetUrl, string LinkType, int? HttpStatusCode, bool? IsBroken, bool IsRedirect, string? FinalUrl);
public sealed record ReportLinksDto(int InternalLinks, int ExternalLinks, int BrokenInternalLinks, int RedirectingInternalLinks, int OrphanPageCandidates,
    IReadOnlyList<ReportLinkDto> Links, IReadOnlyList<ReportIssueRowDto> Issues, int? BrokenExternalLinks = null, int? ExternalLinksNotChecked = null,
    IReadOnlyList<ReportLinkDto>? BrokenExternal = null, IReadOnlyList<ReportOrphanPageDto>? OrphanPages = null);

/// <summary>An orphan page candidate (no incoming internal link was detected); a candidate, not a confirmed orphan.</summary>
public sealed record ReportOrphanPageDto(string PageUrl, string? Evidence);

public sealed record ReportSitemapFileDto(string SitemapUrl, string SitemapType, int UrlCount, string ValidationStatus);
public sealed record ReportSitemapDto(int SitemapCount, int TotalUrls, int ErrorUrls, string DiscoveryStatus, string ComparisonState, int? CrawlOnlyUrls, int? SitemapOnlyUrls,
    IReadOnlyList<ReportSitemapFileDto> Sitemaps, IReadOnlyList<ReportIssueRowDto> Issues);

public sealed record ReportPerformancePageDto(
    string PageUrl, string Device, string MeasurementType, string Source, DateTimeOffset MeasuredAt, decimal? Score, decimal? Lcp, decimal? Inp, decimal? Cls,
    decimal? Fcp = null, decimal? Ttfb = null, decimal? SpeedIndex = null);
public sealed record ReportPerformanceDto(string Provider, IReadOnlyList<string> UnavailableMetrics, IReadOnlyList<ReportPerformancePageDto> Pages,
    IReadOnlyList<PerformanceMetricSummaryDto>? MetricSummary = null, IReadOnlyList<PerformanceTrendPointDto>? Trend = null, decimal? AverageScoreMobile = null,
    decimal? AverageScoreDesktop = null);

// ---- report center overview and cancel ----

/// <summary>Dapper row of the report overview counts.</summary>
public sealed class OnPageReportOverviewRow
{
    public int TotalReports { get; set; }
    public int Completed { get; set; }
    public int InProgress { get; set; }
    public int Failed { get; set; }
    public int Cancelled { get; set; }
    public long Downloads { get; set; }
}

/// <summary>The Report Center cards: reports by state and the number of export downloads for the same scope and period.</summary>
public sealed record OnPageReportOverviewDto(int TotalReports, int Completed, int InProgress, int Failed, int Cancelled, long Downloads);

// ---- share ----

/// <summary>Recipients must be members of the caller's organization; the message is plain text (encoded in the email).</summary>
public sealed record OnPageReportShareInput(IReadOnlyList<string> Recipients, string? Message);

public sealed record OnPageReportShareResultDto(int Sent, int Skipped);
