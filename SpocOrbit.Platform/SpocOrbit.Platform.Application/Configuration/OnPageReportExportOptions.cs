namespace SpocOrbit.Platform.Application.Configuration;

/// <summary>
/// DG-ON-014 Flow 2 export settings (section "OnPageReports:Exports"). Every value has a default, so the section is optional; no secrets live here
/// (files are stored in the database, there are no storage credentials).
/// </summary>
public sealed class OnPageReportExportOptions
{
    public const string SectionName = "OnPageReports:Exports";

    /// <summary>Default lifetime of an export file; the organization's audit_retention_days plan limit can only shorten it.</summary>
    public int RetentionDays { get; set; } = 30;

    /// <summary>Largest stored export file.</summary>
    public int MaxFileBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>Rows included per CSV dataset; more rows are cut and the dataset is marked partial.</summary>
    public int MaxRows { get; set; } = 5000;

    /// <summary>Rows per table in the PDF executive summary.</summary>
    public int ExecutiveSummaryRows { get; set; } = 10;

    /// <summary>Attempts per export (transient failures only are retried).</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Backoff before a retried export is claimed again: attempt number times this many seconds.</summary>
    public int RetryBackoffSeconds { get; set; } = 30;

    /// <summary>The web app's base URL used for the links in report emails. Defaults to Auth:FrontendUrl; when empty the emails carry no link.</summary>
    public string FrontendUrl { get; set; } = string.Empty;

    /// <summary>Expired export files removed per cleanup batch.</summary>
    public int CleanupBatchSize { get; set; } = 200;
}
