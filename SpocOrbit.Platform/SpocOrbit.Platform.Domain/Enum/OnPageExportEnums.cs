namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>DG-ON-014 Flow 2: lifecycle of an export job. Persisted by name in <c>onpage_report_exports.status</c>. Archived keeps the record but drops the file.</summary>
public enum OnPageExportStatus
{
    Queued = 0,
    Processing = 1,
    Finalizing = 2,
    Completed = 3,
    Failed = 4,
    Cancelled = 5,
    Archived = 6
}

/// <summary>DG-ON-014 F2.1/F2.2: what an export contains. <see cref="ExecutiveSummary"/> is the PDF; the others are CSV datasets. Persisted by name.</summary>
public enum OnPageExportDataset
{
    ExecutiveSummary = 0,
    TechnicalIssues = 1,
    Metadata = 2,
    Content = 3,
    Links = 4,
    Sitemap = 5,
    Performance = 6,
    PageData = 7,
    /// <summary>The CSV of the export dialog ("Detailed issue and page data"): the technical issues and the page data in one file.</summary>
    IssuesAndPages = 8
}
