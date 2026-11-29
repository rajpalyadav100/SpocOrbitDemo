using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SpocOrbit.Platform.Application.Models.StructuredData;

// BE-ON-009: DTOs, rows and filters of the Structured Data feature. camelCase JSON; statuses are returned as names.

public static class StructuredDataIssueStatuses
{
    public const string Open = "Open";
    public const string Ignored = "Ignored";
    public const string Resolved = "Resolved";

    /// <summary>GAP-10: ignored for this audit only (the website-wide Ignore is <see cref="Ignored"/>).</summary>
    public const string IgnoredThisRun = "IgnoredThisRun";

    /// <summary>GAP-10: marked fixed by a user for this audit, not yet verified (unlike <see cref="Resolved"/>).</summary>
    public const string Fixed = "Fixed";

    /// <summary>GAP-10: values a member may set through the status endpoint. Resolved is never settable.</summary>
    /// <remarks>GAP-18: the unified issue status set plus the per-audit IgnoredThisRun overlay.</remarks>
    public static readonly string[] Settable = { Open, AuditHistory.IssueStatuses.InReview, AuditHistory.IssueStatuses.Accepted, Ignored, Fixed, IgnoredThisRun };
}

/// <summary>Allow-lists shared by the request validators (every filter and sort field).</summary>
public static class StructuredDataValidation
{
    public static readonly string[] Severities = { "Error", "Warning", "Info" };
    public static readonly string[] IssueStatuses = { "Open", "InReview", "Accepted", "Ignored", "Resolved", "IgnoredThisRun", "Fixed" }; // GAP-10 per-run, GAP-18 unified
    public static readonly string[] ParsingStatuses = { "Valid", "Unsupported", "Invalid", "Failed" };
    public static readonly string[] ValidationStatuses = { "Valid", "NotValidated", "Warning", "Invalid" };
    public static readonly string[] Formats = { "JsonLd", "Microdata" };
    public static readonly string[] IssueSortFields = { "ruleCode", "severity", "affectedPages", "schemaType", "status" };
    public static readonly string[] PageSortFields = { "url", "entityCount", "issueCount", "lastCrawled" };
    public static readonly string[] EntitySortFields = { "pageUrl", "schemaType", "detectedAt", "validationStatus" };
    public static readonly string[] SortDirections = { "asc", "ascending", "desc", "descending" };

    public static bool IsAllOrOneOf(string? value, params string[] allowed) =>
        string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase) || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsEmptyOrOneOf(string? value, string[] allowed) => string.IsNullOrWhiteSpace(value) || allowed.Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsRuleCode(string? value) =>
        string.IsNullOrWhiteSpace(value) || Regex.IsMatch(value, @"^(?i)SD-\d{3}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static bool IsDescending(string? sortDirection) => (sortDirection ?? "asc").StartsWith("desc", StringComparison.OrdinalIgnoreCase);

    /// <summary>Maps a status name to its persisted tinyint, or null for empty/All/unknown.</summary>
    public static int? Index(string? value, string[] ordered)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("All", StringComparison.OrdinalIgnoreCase)) return null;
        var i = Array.FindIndex(ordered, s => s.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        return i < 0 ? null : i;
    }
}

// ---- filters ----
public sealed record StructuredDataIssueFilter(string? Search, string? RuleCode, string? SchemaType, string? Severity, string? Status, string? PageUrl, string? SortBy, bool Descending);
public sealed record StructuredDataPageFilter(string? Search, string? SchemaType, string? ParsingStatus, string? ValidationStatus, string? SortBy, bool Descending);
public sealed record StructuredDataEntityFilter(string? Search, string? SchemaType, string? Format, string? ParsingStatus, string? ValidationStatus, string? SortBy, bool Descending);

// ---- GAP-07: CSV export ----

/// <summary>GAP-07: a streamed CSV. The writer runs after the response starts, so ownership is proven before this is returned.</summary>
public sealed record StructuredDataExportDto(string FileName, Func<Stream, CancellationToken, Task> WriteAsync);

/// <summary>GAP-07: exportable datasets (the Issues and Schema Entities tabs).</summary>
public static class StructuredDataExportScopes
{
    public const string Issues = "issues";
    public const string Entities = "entities";
    public static readonly IReadOnlyList<string> All = new[] { Issues, Entities };
}

// ---- DTOs ----
public sealed record StructuredDataRunResultDto(Guid AuditId, Guid RunId, string Status, string Message, bool AlreadyInProgress);
public sealed record StructuredDataDistributionItemDto(string Key, string Label, int Count);
public sealed record StructuredDataSourceDto(string Source, string Version, int Entities);
public sealed record StructuredDataInsightDto(string Level, string Message);

public sealed record StructuredDataSummaryDto(
    Guid WebsiteId, Guid AuditId, string Status, DateTimeOffset? EvaluatedAt, string? ValidatorVersion, string? RuleSetVersion,
    int PagesAnalyzed, int PagesWithStructuredData, int PagesWithoutStructuredData, int TotalEntities, int ValidEntities, int InvalidEntities, int WarningEntities,
    int NotValidatedEntities, int TotalIssues, IReadOnlyList<StructuredDataDistributionItemDto> SchemaTypes, IReadOnlyList<StructuredDataDistributionItemDto> Validation,
    IReadOnlyList<StructuredDataSourceDto> Sources, IReadOnlyList<StructuredDataInsightDto> Insights, int FailedPages, string Disclaimer);

public sealed record StructuredDataIssueDto(
    Guid Id, string RuleCode, string RuleName, string SchemaType, string Category, string Severity, string RuleVersion, string ValidatorVersion, int AffectedPages,
    int Occurrences, string Status, string? ExampleEvidence, string Recommendation, DateTimeOffset? FirstDetectedAt, DateTimeOffset? LastDetectedAt);

public sealed record StructuredDataAffectedDto(Guid CrawlPageId, string Url, Guid? EntityId, string? Property, string Message, string? Evidence);
public sealed record StructuredDataIssueHistoryDto(Guid AuditId, DateTimeOffset EvaluatedAt, int AffectedPages, string Status);

public sealed record StructuredDataIssueDetailDto(
    StructuredDataIssueDto Issue, Guid AuditId, string Description, string Recommendation, string ValidationSource, string ValidatorVersion, int TotalOccurrences,
    IReadOnlyList<StructuredDataAffectedDto> AffectedPages, string? SourceSnippet, DateTimeOffset? EvaluatedAt, IReadOnlyList<StructuredDataIssueHistoryDto> History);

public sealed record StructuredDataStatusUpdateDto(Guid IssueId, string RuleCode, string Status, int UpdatedFindings);

public sealed record StructuredDataPageDto(Guid CrawlPageId, string Url, int EntityCount, IReadOnlyList<string> SchemaTypes, string ParsingStatus, string ValidationStatus,
    int IssueCount, DateTimeOffset? LastCrawledAt);

public sealed record StructuredDataEntityDto(
    Guid Id, Guid CrawlPageId, string PageUrl, string? SchemaType, string? EntityName, string SourceFormat, string ParsingStatus, string ValidationStatus, string RichResultEligibility,
    string ValidatorVersion, DateTimeOffset DetectedAt, int IssueCount);

public sealed record StructuredDataPropertyDto(string Property, string? Value, string Status, string? Message, string? RuleCode);
public sealed record StructuredDataParseIssueDto(string Code, string Message, string? Property, string? Snippet);
public sealed record StructuredDataAuditRunDto(Guid AuditId, DateTimeOffset? CompletedAt, string? RuleSetVersion);

public sealed record StructuredDataEntityDetailDto(
    StructuredDataEntityDto Entity, Guid AuditId, string? OriginalType, string TypeSupport, string? EntityIdentifier, JsonNode? NormalizedData, string? RawData,
    IReadOnlyList<StructuredDataParseIssueDto> ParsingIssues, IReadOnlyList<StructuredDataPropertyDto> Properties, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings,
    string ValidationSource, string Disclaimer, StructuredDataAuditRunDto AuditRun);

// ---- snapshot stored in seo_structured_data_runs.results_json ----
public sealed record StructuredDataAffected(Guid CrawlPageId, string Url, Guid? EntityId, string? Property, string Message, string? Evidence);
public sealed record StructuredDataRuleResult(
    string RuleCode, string RuleName, string SchemaType, string Category, string Severity, string RuleVersion, string Description, string Recommendation,
    int AffectedPages, int Occurrences, IReadOnlyList<StructuredDataAffected> Affected);
public sealed record StructuredDataResults(IReadOnlyList<StructuredDataRuleResult> Rules, int PagesProcessed, int FailedPages, int Entities);

// ---- repository rows ----
public sealed class StructuredDataRunRow
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public string ValidatorVersion { get; set; } = string.Empty;
    public string RuleSetVersion { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Phase { get; set; }
    public int IssueCount { get; set; }
    public string? ResultsJson { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class StructuredDataWorkItem
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
    public int AttemptCount { get; set; }
}

public sealed class StructuredDataFactsRow
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? StructuredDataJson { get; set; }
    public string? ContentHash { get; set; }
}

/// <summary>One entity to upsert; serialized as JSON for a set-based MERGE. Id is generated for new rows only.</summary>
public sealed record StructuredDataEntityUpsert(
    Guid CrawlPageId, string PageUrl, string SourceFormat, string EntityKey, string? SchemaType, string? OriginalType, int TypeSupport, string? EntityName, string? EntityIdentifier,
    string? RawData, string? NormalizedData, int ParsingStatus, int ValidationStatus, int RichResultStatus, string ValidationSource, string ValidatorVersion, string? ParseIssues,
    string? ValidationErrors, string? ValidationWarnings, string? PropertyResults, string? FindingsJson, int IssueCount, string? ContentHash);

public sealed class StructuredDataEntityRow
{
    public Guid Id { get; set; }
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string SourceFormat { get; set; } = string.Empty;
    public string? SchemaType { get; set; }
    public string? OriginalType { get; set; }
    public int TypeSupport { get; set; }
    public string? EntityName { get; set; }
    public string? EntityIdentifier { get; set; }
    public string? RawData { get; set; }
    public string? NormalizedData { get; set; }
    public int ParsingStatus { get; set; }
    public int ValidationStatus { get; set; }
    public int RichResultStatus { get; set; }
    public string ValidationSource { get; set; } = string.Empty;
    public string ValidatorVersion { get; set; } = string.Empty;
    public string? ParseIssues { get; set; }
    public string? ValidationErrors { get; set; }
    public string? ValidationWarnings { get; set; }
    public string? PropertyResults { get; set; }
    public int IssueCount { get; set; }
    public DateTimeOffset DetectedAt { get; set; }
}

public sealed class StructuredDataPageRow
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public int EntityCount { get; set; }
    public string? SchemaTypes { get; set; }
    public int ParsingStatus { get; set; }
    public int ValidationStatus { get; set; }
    public int IssueCount { get; set; }
    public DateTimeOffset? LastCrawledAt { get; set; }
}

public sealed class StructuredDataSummaryRow
{
    public int PagesAnalyzed { get; set; }
    public int PagesWithStructuredData { get; set; }
    public int TotalEntities { get; set; }
    public int ValidEntities { get; set; }
    public int InvalidEntities { get; set; }
    public int WarningEntities { get; set; }
    public int NotValidatedEntities { get; set; }
}

public sealed class StructuredDataCountRow
{
    public string Key { get; set; } = string.Empty;
    public string? Extra { get; set; }
    public int Count { get; set; }
}

public sealed class StructuredDataFindingDateRow
{
    public string RuleCode { get; set; } = string.Empty;
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
}

public sealed class StructuredDataRuleStatusRow
{
    public string RuleCode { get; set; } = string.Empty;
    public int OpenCount { get; set; }
    public int ResolvedCount { get; set; }
    public int IgnoredCount { get; set; }

    /// <summary>GAP-18: the unified status shared by every lifecycle issue of the rule, or null when they differ or none exists yet.</summary>
    public string? ReviewStatus { get; set; }
}
