using SpocOrbit.Platform.Domain.Enum;

namespace SpocOrbit.Platform.Application.Models.OnPageReports;

// DG-ON-014 Flow 2: export jobs, downloads and history.

/// <summary>Allow-lists and helpers shared by the validators, the service and the repository (unknown values never reach SQL).</summary>
public static class OnPageExportRules
{
    public const int MaxNameLength = 200;
    public const int MaxCleanupBatches = 20;
    public const int MaxCleanupRunAttempts = 3;

    public static readonly string[] Statuses = Enum.GetNames<OnPageExportStatus>();
    public static readonly string[] Formats = Enum.GetNames<OnPageReportFormat>();
    public static readonly string[] SortFields = { "requested", "completed", "name", "status", "format", "size" };

    /// <summary>Exports that are still queued or running (cannot be archived; can be cancelled).</summary>
    public static bool IsActive(OnPageExportStatus status) =>
        status is OnPageExportStatus.Queued or OnPageExportStatus.Processing or OnPageExportStatus.Finalizing;

    public static bool TryParseStatus(string? value, out OnPageExportStatus status) =>
        Enum.TryParse(value?.Trim(), true, out status) && Enum.IsDefined(status);

    public static bool TryParseDataset(string? value, out OnPageExportDataset dataset) =>
        Enum.TryParse(value?.Trim(), true, out dataset) && Enum.IsDefined(dataset);

    /// <summary>The camelCase API key of a dataset (for example <c>pageData</c>).</summary>
    public static string DatasetKey(OnPageExportDataset dataset)
    {
        var name = dataset.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    /// <summary>The report section a CSV dataset is built from (PageData and ExecutiveSummary have none).</summary>
    public static OnPageReportSection? SectionOf(OnPageExportDataset dataset) => dataset switch
    {
        OnPageExportDataset.TechnicalIssues => OnPageReportSection.TechnicalIssues,
        OnPageExportDataset.Metadata => OnPageReportSection.Metadata,
        OnPageExportDataset.Content => OnPageReportSection.Content,
        OnPageExportDataset.Links => OnPageReportSection.Links,
        OnPageExportDataset.Sitemap => OnPageReportSection.Sitemap,
        OnPageExportDataset.Performance => OnPageReportSection.Performance,
        _ => null
    };

    public static string DatasetLabel(OnPageExportDataset dataset) => dataset switch
    {
        OnPageExportDataset.ExecutiveSummary => "Executive Summary",
        OnPageExportDataset.TechnicalIssues => "Technical Issues",
        OnPageExportDataset.PageData => "Page Data",
        OnPageExportDataset.IssuesAndPages => "Issues and Page Data",
        _ => dataset.ToString()
    };
}

// ---- Dapper rows ----

/// <summary>An export job joined with its report (name, type, audit) and the requester's display name. Never carries the file bytes.</summary>
public sealed class OnPageExportRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid ReportId { get; set; }
    public string ReportName { get; set; } = "";
    public string ReportType { get; set; } = "";
    public Guid AuditSnapshotId { get; set; }
    public string Name { get; set; } = "";
    public string Format { get; set; } = "";
    public string Dataset { get; set; } = "";
    public string FiltersJson { get; set; } = "{}";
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
    public string? ErrorKind { get; set; }
    public int AttemptCount { get; set; }
    public string? FileName { get; set; }
    public string? ContentType { get; set; }
    public long? SizeBytes { get; set; }
    public string? Checksum { get; set; }
    public bool HasFile { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? FileDeletedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public int DownloadCount { get; set; }
}

/// <summary>The stored file of an export (or of a Flow 1 report) with everything the download authorization needs. Bytes are null once removed.</summary>
public sealed class OnPageStoredFileRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid ReportId { get; set; }
    public string Status { get; set; } = "";
    public string? FileName { get; set; }
    public string? ContentType { get; set; }
    public string? Checksum { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? FileDeletedAt { get; set; }
    public byte[]? FileBytes { get; set; }
}

/// <summary>Everything needed to insert a Queued export.</summary>
public sealed record NewOnPageExport(
    Guid Id, Guid OrganizationId, Guid WebsiteId, Guid ReportId, string Name, string Format, string Dataset, string FiltersJson,
    string? IdempotencyKey, Guid RequestedBy, DateTimeOffset RequestedAt, string StatusHistoryJson);

/// <summary>Outcome of one export-file cleanup batch.</summary>
public sealed record OnPageExportCleanupBatch(int FilesRemoved, long BytesFreed);

// ---- contracts ----

/// <summary>The export request. The organization is never part of it (it comes from the token).</summary>
public sealed record OnPageExportRequestInput(Guid ReportId, string Format, string? Dataset, IReadOnlyList<string>? Sections);

public sealed record OnPageExportDto(
    Guid Id, Guid ReportId, string ReportName, string ReportType, Guid WebsiteId, Guid AuditRunId, string Name, string Format, string Dataset,
    string Status, int ProgressPercent, DateTimeOffset RequestedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, Guid RequestedBy,
    string? RequestedByName, long? SizeBytes, DateTimeOffset? ExpiresAt, bool DownloadAvailable, string? Error, int Attempts,
    long? EstimatedSizeBytes = null, int? EstimatedSeconds = null);

public sealed record OnPageExportStatusDto(
    Guid Id, string Status, int ProgressPercent, DateTimeOffset RequestedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, long? SizeBytes,
    string? Error, int Attempts, IReadOnlyList<OnPageReportStatusEntryDto> History, long? EstimatedSizeBytes = null, int? EstimatedSeconds = null);

public sealed record OnPageExportListFilter(
    int Page, int PageSize, Guid? ReportId, string? Search, string? Status, string? Format, DateTimeOffset? From, DateTimeOffset? To,
    string? SortBy, string? SortDirection, bool IncludeArchived, Guid? WebsiteId = null);

/// <summary>A file to stream to the caller. Never carries a storage path.</summary>
public sealed record OnPageExportDownload(string FileName, string ContentType, byte[] Bytes);

// ---- page data (CSV dataset "pageData") ----

public sealed record ReportPageDataRowDto(
    string PageUrl, int? StatusCode, string? Title, string? CanonicalUrl, string? Indexability, int? WordCount, double? QualityScore, string? PageType,
    int? MetadataIssues, int? ContentIssues);

public sealed record ReportPageDataDto(IReadOnlyList<ReportPageDataRowDto> Pages);
