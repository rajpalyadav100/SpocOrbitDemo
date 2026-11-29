namespace SpocOrbit.Platform.Application.Models.LinksImages;

// ---- DG-ON-007 DTOs (camelCase JSON, string enums). "audit" == crawl job. Extra fields are additive. ----

public static class LinksImagesIssueStatuses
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

public static class LinksImagesIssueTypes
{
    public const string Link = "Link";
    public const string Image = "Image";
    public const string All = "All";
}

public static class LinksImagesExportScopes
{
    public const string Issues = "issues";
    public const string Links = "links";
    public const string Images = "images";
}

/// <summary>Result of the run endpoint. The analysis is asynchronous: <see cref="Status"/> is "Pending" or "Running".
/// <see cref="AlreadyInProgress"/> is true when a submission for this audit was already queued, so duplicates never start a second run.</summary>
public sealed record LinksImagesRunResultDto(Guid AuditId, Guid RunId, string Status, string Message, bool AlreadyInProgress);

public sealed record LinksImagesDistributionItemDto(string Key, string Label, int Count);

/// <summary><see cref="Tone"/> is success, warning or info.</summary>
public sealed record LinksImagesInsightDto(string Tone, string Text);

/// <summary>Crawl coverage context: orphan results are candidates because pages that were not crawled or extracted may still link to a page.</summary>
public sealed record LinksImagesCoverageDto(int PagesDiscovered, int PagesCrawled, int PagesExtracted, double CoveragePercent);

public sealed record LinksImagesTabCountsDto(int LinkIssues, int ImageIssues, int InternalLinks, int Images);

/// <summary><see cref="Status"/> is "NotEvaluated", "Pending", "Running", "Completed" or "CompletedWithErrors"; counts are zero unless an analysis
/// completed. <see cref="OutgoingLinks"/> are links to other sites. <see cref="OrphanPageCandidates"/> are candidates, not confirmed orphans.
/// GAP-11: <see cref="Changes"/> holds the % change of each KPI versus the previous analyzed audit, keyed by the camelCase KPI field name
/// (e.g. "totalInternalLinks"); a KPI whose previous value was zero is omitted, and the map is null when there is nothing to compare with.</summary>
public sealed record LinksImagesSummaryDto(Guid WebsiteId, Guid AuditId, string Status, DateTimeOffset? EvaluatedAt, string? RuleSetVersion,
    int TotalInternalLinks, int OutgoingLinks, int BrokenInternalLinks, int RedirectingInternalLinks, int OrphanPageCandidates, int ImagesAnalyzed, int ImageIssues,
    IReadOnlyList<LinksImagesDistributionItemDto> LinkIssueDistribution, IReadOnlyList<LinksImagesDistributionItemDto> ImageIssueDistribution,
    IReadOnlyList<LinksImagesDistributionItemDto> InternalLinkDistribution, IReadOnlyList<LinksImagesInsightDto> KeyInsights,
    LinksImagesCoverageDto Coverage, IReadOnlyList<string> FailedRules, LinksImagesTabCountsDto TabCounts,
    IReadOnlyDictionary<string, double>? Changes = null);

/// <summary><see cref="Type"/> is "Link" or "Image"; <see cref="Status"/> is Open, Ignored or Resolved (no affected page).</summary>
public sealed record LinksImagesIssueDto(Guid Id, string RuleCode, string RuleName, string Type, string Category, string Severity, string RuleVersion,
    int AffectedPages, int Occurrences, string Status, string? SampleEvidence, string Recommendation, DateTimeOffset? FirstDetectedAt, DateTimeOffset? LastDetectedAt);

/// <summary>
/// One occurrence of an issue: the referring page and, depending on the rule, the target link (with HTTP and redirect information) or the image.
/// Design gap 5 (additive): the link's anchor text, the image's alt text and when the referring page was fetched; null when unknown, including
/// for snapshots taken before this change.
/// </summary>
public sealed record LinksImagesAffectedPageDto(Guid CrawlPageId, string Url, string Evidence, string? TargetUrl, int? HttpStatus, string? FinalUrl,
    int? RedirectHops, string? ImageUrl, string? AnchorText = null, string? AltText = null, DateTimeOffset? LastCrawledAt = null);

public sealed record LinksImagesIssueHistoryDto(Guid AuditId, DateTimeOffset EvaluatedAt, int AffectedPages, string Status);

/// <summary><see cref="AffectedPages"/> holds at most the first N occurrences (<see cref="TotalOccurrences"/> is the real count).</summary>
public sealed record LinksImagesIssueDetailDto(LinksImagesIssueDto Issue, Guid AuditId, string RuleVersion, string Description, string Recommendation,
    string RecommendedAction, int TotalOccurrences, IReadOnlyList<LinksImagesAffectedPageDto> AffectedPages, LinksImagesAffectedPageDto? Example,
    DateTimeOffset? EvaluatedAt, LinksImagesCoverageDto Coverage, IReadOnlyList<LinksImagesIssueHistoryDto> History);

/// <summary><see cref="FindingsUpdated"/> is the number of persisted findings of the rule whose status changed.</summary>
public sealed record LinksImagesStatusUpdateDto(Guid IssueId, string RuleCode, string Status, int FindingsUpdated);

/// <summary>An internal or external link occurrence. <see cref="IncomingLinkCount"/> counts the internal links to the target page; <see cref="OutgoingLinkCount"/>
/// counts the internal links on the source page. <see cref="ValidationStatus"/> is NotChecked, Checked, Skipped or Failed.</summary>
public sealed record LinksImagesLinkDto(Guid Id, Guid SourcePageId, string SourceUrl, string TargetUrl, string? NormalizedTargetUrl, Guid? TargetPageId,
    string LinkType, string? AnchorText, string? Rel, bool IsNofollow, int? HttpStatusCode, string? FinalUrl, int? RedirectHopCount, bool IsRedirect,
    bool? IsBroken, string ValidationStatus, DateTimeOffset? CheckedAt, int IncomingLinkCount, int OutgoingLinkCount);

/// <summary><see cref="AltStatus"/> is Missing, Empty (decorative candidate) or Present; <see cref="ValidationStatus"/> is NotChecked, Available, Broken,
/// Skipped or Failed (a validation failure is not a confirmed issue).</summary>
public sealed record LinksImagesImageDto(Guid Id, Guid PageId, string PageUrl, string ImageUrl, string? AltText, string AltStatus, bool IsDecorativeCandidate,
    int? WidthAttribute, int? HeightAttribute, int? NaturalWidth, int? NaturalHeight, long? FileSizeBytes, string? ContentType, string? Format, string? Loading,
    string ValidationStatus, int? HttpStatusCode, DateTimeOffset? CheckedAt);

/// <summary>A streamed CSV: the writer runs after the response starts, so ownership is proven before this is returned.</summary>
public sealed record LinksImagesExportDto(string FileName, Func<Stream, CancellationToken, Task> WriteAsync);

// ---- filters ----

/// <summary>SortBy: ruleCode, severity, affectedPages, category, status (null = severity then occurrences). Type: Link, Image or All.</summary>
public sealed record LinksImagesIssueFilter(string? Search, string? Type, string? Status, string? Severity, string? Category, string? RuleCode,
    string? SortBy = null, bool Descending = false);

/// <summary>LinkType: Internal, External or All. Status: 2xx/3xx/4xx/5xx, an exact code, or NotChecked. SortBy: sourceUrl, targetUrl, anchor, status, hops.</summary>
public sealed record LinksImagesLinkFilter(string? Search, string? LinkType, string? Status, bool? Redirecting, string? SortBy = null, bool Descending = false);

/// <summary>AltStatus: Missing, Empty or Present. ValidationStatus: NotChecked, Available, Broken, Skipped or Failed. Issue: MissingAlt, LargePayload,
/// MissingDimensions or Broken. SortBy: pageUrl, imageUrl, size, status.</summary>
public sealed record LinksImagesImageFilter(string? Search, string? AltStatus, string? Format, long? MinBytes, long? MaxBytes, string? ValidationStatus,
    string? Issue, string? SortBy = null, bool Descending = false);

// ---- stored evaluation snapshot (seo_link_image_runs.results_json) ----

public sealed record LinksImagesAffected(Guid CrawlPageId, string Url, string Evidence, string? TargetUrl, int? HttpStatus, string? FinalUrl, int? Hops,
    string? ImageUrl, string? AnchorText = null, string? AltText = null, DateTimeOffset? LastCrawledAt = null);

public sealed record LinksImagesRuleResult(string RuleCode, string RuleName, string IssueKind, string Category, string Severity, string RuleVersion,
    string Description, string Recommendation, int AffectedPages, int TotalFindings, IReadOnlyList<LinksImagesAffected> Affected);

public sealed record LinksImagesStats(int TotalInternalLinks, int OutgoingLinks, int PagesEvaluated, int LinkedPages, int LowLinkedPages, int OrphanCandidates,
    int ImagesAnalyzed, int ImagesWithAlt, int LinksNotValidated, int LinksValidationFailed, int ImagesNotValidated, int PagesDiscovered, int PagesCrawled,
    int PagesExtracted, double CoveragePercent);

public sealed record LinksImagesResults(LinksImagesStats Stats, IReadOnlyList<LinksImagesRuleResult> Rules, IReadOnlyList<string> FailedRules);

// ---- Dapper rows and repository inputs ----

public sealed class LinksImagesRunRow
{
    public Guid Id { get; set; }
    public Guid CrawlJobId { get; set; }
    public string RuleSetVersion { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Phase { get; set; }
    public int IssueCount { get; set; }
    public string? ResultsJson { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>A claimed queued run. Tenant, website and audit come from the stored row, never from a caller.</summary>
public sealed class LinksImagesWorkItem
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid CrawlJobId { get; set; }
}

public sealed class LinksImagesFindingDateRow
{
    public string RuleCode { get; set; } = string.Empty;
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }
}

/// <summary>Persisted finding counts of one rule by status (Open=0, Resolved=1, Ignored=2).</summary>
public sealed class LinksImagesRuleStatusRow
{
    public string RuleCode { get; set; } = string.Empty;
    public int OpenCount { get; set; }
    public int ResolvedCount { get; set; }
    public int IgnoredCount { get; set; }

    /// <summary>GAP-18: the unified status shared by every lifecycle issue of the rule, or null when they differ or none exists yet.</summary>
    public string? ReviewStatus { get; set; }
}

/// <summary>A page's stored facts: only the link and image JSON needed to extract occurrences (never HTML).</summary>
public sealed class LinksImagesFactsRow
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? LinksJson { get; set; }
    public string? ImagesJson { get; set; }
}

/// <summary>A link occurrence to insert. Serialized to JSON for a set-based, idempotent insert (unique per crawl job and occurrence hash).</summary>
public sealed record LinksImagesLinkInsert(Guid CrawlPageId, string TargetUrl, string NormalizedTarget, Guid? TargetPageId, int LinkType, string? AnchorText,
    string? RelValue, bool IsNofollow, int CheckStatus, int? HttpStatus, string? FinalUrl, int? Hops, bool? IsBroken, DateTimeOffset? CheckedAt, string OccurrenceHash);

public sealed record LinksImagesImageInsert(Guid CrawlPageId, string ImageUrl, string NormalizedUrl, string? AltText, bool IsDecorative, int? Width, int? Height,
    string? Loading, string OccurrenceHash);

/// <summary>Validation result of one distinct normalized link target, applied to every unchecked occurrence of it in the audit.</summary>
public sealed record LinksImagesLinkCheckSave(string NormalizedTarget, int CheckStatus, int? HttpStatus, string? FinalUrl, int? Hops, bool? IsBroken,
    string? Error, DateTimeOffset CheckedAt);

/// <summary>Validation result of one distinct image URL. GAP-29 adds the natural dimensions parsed from the image header (null when unknown).</summary>
public sealed record LinksImagesImageCheckSave(string NormalizedUrl, int Status, int? HttpStatus, string? ContentType, string? Format, long? Bytes,
    string? Error, DateTimeOffset CheckedAt, int? NaturalWidth = null, int? NaturalHeight = null);

public sealed class LinksImagesLinkRow
{
    public Guid Id { get; set; }
    public Guid SourcePageId { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string TargetUrl { get; set; } = string.Empty;
    public string? NormalizedTargetUrl { get; set; }
    public Guid? TargetPageId { get; set; }
    public int LinkType { get; set; }
    public string? AnchorText { get; set; }
    public string? Rel { get; set; }
    public bool IsNofollow { get; set; }
    public int? HttpStatusCode { get; set; }
    public string? FinalUrl { get; set; }
    public int? RedirectHopCount { get; set; }
    public int CheckStatus { get; set; }
    public bool? IsBroken { get; set; }
    public DateTimeOffset? CheckedAt { get; set; }
    public int IncomingLinkCount { get; set; }
    public int OutgoingLinkCount { get; set; }
}

public sealed class LinksImagesImageRow
{
    public Guid Id { get; set; }
    public Guid PageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string? AltText { get; set; }
    public bool IsDecorativeCandidate { get; set; }
    public int? WidthAttribute { get; set; }
    public int? HeightAttribute { get; set; }
    public int? NaturalWidth { get; set; }
    public int? NaturalHeight { get; set; }
    public long? FileSizeBytes { get; set; }
    public string? ContentType { get; set; }
    public string? Format { get; set; }
    public string? Loading { get; set; }
    public int Status { get; set; }
    public int? HttpStatusCode { get; set; }
    public DateTimeOffset? CheckedAt { get; set; }
}
