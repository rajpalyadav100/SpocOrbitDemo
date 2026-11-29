namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>DG-ON-014: generation lifecycle of an On-Page SEO report. Persisted by name in <c>onpage_reports.status</c>.</summary>
public enum OnPageReportStatus
{
    Queued = 0,
    Processing = 1,
    Finalizing = 2,
    Completed = 3,
    Failed = 4,
    Cancelled = 5
}

/// <summary>DG-ON-014 F1.1: the supported On-Page SEO report categories. Persisted by name.</summary>
public enum OnPageReportType
{
    FullOnPage = 0,
    Custom = 1,
    TechnicalIssues = 2,
    Metadata = 3,
    Content = 4,
    Links = 5,
    Sitemap = 6,
    Performance = 7,
    DetailedPageIssues = 8
}

/// <summary>DG-ON-014 F1.3: the seven report sections. The API key is the camelCase name (for example <c>technicalIssues</c>).</summary>
public enum OnPageReportSection
{
    Summary = 0,
    TechnicalIssues = 1,
    Metadata = 2,
    Content = 3,
    Links = 4,
    Sitemap = 5,
    Performance = 6
}

/// <summary>DG-ON-014: export formats the report generator produces.</summary>
public enum OnPageReportFormat
{
    Pdf = 0,
    Csv = 1
}
