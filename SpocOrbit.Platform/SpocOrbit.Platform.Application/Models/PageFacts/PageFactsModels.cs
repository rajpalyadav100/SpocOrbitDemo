using System.Text.Json;

namespace SpocOrbit.Platform.Application.Models.PageFacts;

// ---- DG-ON-003 DTOs (camelCase JSON, string enums). "audit" == crawl job. ----

/// <summary>API 1: result of queueing extraction. <c>Status</c> is "Queued" (work scheduled) or "NothingToExtract".</summary>
public sealed record StartExtractionResponse(Guid AuditId, string Status, int TotalPages, int EligiblePages, string Message);

/// <summary>API 2. <c>ExtractedPages</c> = Completed with title, meta description and H1 all present; <c>PartialPages</c> = Completed but
/// missing one of them (never a failure); <c>FailedPages</c> = Failed. All values are computed from persisted rows.</summary>
public sealed record ExtractionSummaryDto(Guid AuditId, string Status, int TotalPages, int ExtractedPages, int PartialPages,
    int FailedPages, int PendingPages, int SkippedPages, int HtmlPages, long TotalImages, long TotalLinks, int StructuredDataPages,
    double CoveragePercentage);

public sealed record CountPercentDto(int Count, double Percentage);

/// <summary>API 3: how many extracted (Completed) pages carry each element. Percentages are over completed pages.</summary>
public sealed record PageFactsOverviewDto(CountPercentDto Titles, CountPercentDto MetaDescriptions, CountPercentDto CanonicalUrls,
    CountPercentDto RobotsDirectives, CountPercentDto Headings, IReadOnlyDictionary<string, int> Languages, CountPercentDto Viewports,
    CountPercentDto StructuredData, CountPercentDto OpenGraph, CountPercentDto Hreflang);

/// <summary>API 4 row.</summary>
public sealed record PageFactListItemDto(Guid CrawlPageId, string Url, string? Title, string? MetaDescription, int H1Count, int WordCount,
    int ImageCount, int InternalLinks, int ExternalLinks, string ExtractionStatus);

/// <summary>API 5: complete normalized facts of one page. JSON collections are returned as structured JSON, never as raw HTML.</summary>
public sealed record PageFactDetailDto(Guid CrawlPageId, Guid AuditId, string Url, string? FinalUrl, int? StatusCode, string? ContentType,
    string ExtractionStatus, string ExtractionVersion, string? ContentHash, string? Title, string? MetaDescription, string? CanonicalUrl,
    string? RobotsMeta, string? XRobotsTag, string? Language, string? Viewport, int? WordCount,
    JsonElement? Headings, JsonElement? Images, JsonElement? Links, JsonElement? StructuredData, JsonElement? OpenGraph,
    JsonElement? SocialMetadata, JsonElement? Hreflang, JsonElement? ResponseHeaders,
    string? ErrorCode, string? ErrorMessage, DateTimeOffset? ExtractedAt);

/// <summary>API 6 row: one extracted element with its source page. Name/Value/Detail meaning depends on the tab
/// (headings: level/text/order; images: alt/url/flags; links: type/url/anchor; structuredData: types/valid/error; response: header/value).</summary>
public sealed record PageFactElementDto(Guid CrawlPageId, string PageUrl, string Type, string? Name, string? Value, string? Detail);

// ---- repository rows (Dapper) ----

public sealed class PageFactsCountsRow
{
    public int TotalPages { get; set; }
    public int Completed { get; set; }
    public int Partial { get; set; }
    public int Failed { get; set; }
    public int Pending { get; set; }
    public int Skipped { get; set; }
    public long TotalImages { get; set; }
    public long TotalLinks { get; set; }
    public int StructuredDataPages { get; set; }
}

public sealed class PageFactsOverviewRow
{
    public int Completed { get; set; }
    public int Titles { get; set; }
    public int MetaDescriptions { get; set; }
    public int CanonicalUrls { get; set; }
    public int Robots { get; set; }
    public int Headings { get; set; }
    public int Viewports { get; set; }
    public int StructuredData { get; set; }
    public int OpenGraph { get; set; }
    public int Hreflang { get; set; }
}

public sealed class PageFactsLanguageRow
{
    public string? Language { get; set; }
    public int PageCount { get; set; }
}

public sealed class PageFactListRow
{
    public Guid CrawlPageId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? MetaDescription { get; set; }
    public int H1Count { get; set; }
    public int WordCount { get; set; }
    public int ImageCount { get; set; }
    public int InternalLinks { get; set; }
    public int ExternalLinks { get; set; }
    public int ExtractionStatus { get; set; }
}

public sealed class PageFactDetailRow
{
    public Guid CrawlPageId { get; set; }
    public Guid CrawlJobId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? FinalUrl { get; set; }
    public int? StatusCode { get; set; }
    public string? ContentType { get; set; }
    public int ExtractionStatus { get; set; }
    public string ExtractionVersion { get; set; } = string.Empty;
    public string? ContentHash { get; set; }
    public string? PageTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? CanonicalUrl { get; set; }
    public string? RobotsMeta { get; set; }
    public string? XRobotsTag { get; set; }
    public string? Language { get; set; }
    public string? Viewport { get; set; }
    public int? WordCount { get; set; }
    public string? HeadingsJson { get; set; }
    public string? ImagesJson { get; set; }
    public string? LinksJson { get; set; }
    public string? StructuredDataJson { get; set; }
    public string? OpenGraphJson { get; set; }
    public string? SocialMetadataJson { get; set; }
    public string? HreflangJson { get; set; }
    public string? ResponseHeadersJson { get; set; }
    public string? ExtractionErrorCode { get; set; }
    public string? ExtractionErrorMessage { get; set; }
    public DateTimeOffset? ExtractedAt { get; set; }
}

public sealed class PageFactElementRow
{
    public Guid CrawlPageId { get; set; }
    public string PageUrl { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Value { get; set; }
    public string? Detail { get; set; }
}

/// <summary>A claimed Pending extraction awaiting a re-fetch (worker side).</summary>
public sealed class PageFactsWorkItem
{
    public Guid CrawlPageId { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public string Url { get; set; } = string.Empty;
}

/// <summary>Validated filter for API 4. Status: null = all; Type: "HTML"/"NonHtml"/null; Issues: "HasIssues"/"NoIssues"/null.</summary>
public sealed record PageFactListFilter(string? Search, int? Status, string? Type, string? Issues, string? SortBy, bool Descending);

public static class PageFactElementTypes
{
    public const string Headings = "headings";
    public const string Images = "images";
    public const string Links = "links";
    public const string StructuredData = "structuredData";
    public const string Response = "response";

    public static readonly IReadOnlyList<string> All = new[] { Headings, Images, Links, StructuredData, Response };
}
