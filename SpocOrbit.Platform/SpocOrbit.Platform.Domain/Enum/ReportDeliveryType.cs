namespace SpocOrbit.Platform.Domain.Enum;

public enum ReportDeliveryType
{
    Weekly = 0,
    CriticalAlert = 1,
    // DG-ON-013 F2: audit and issue lifecycle events (persisted by name in report_deliveries.report_type)
    AuditCompleted = 2,
    AuditPartial = 3,
    AuditFailed = 4,
    NewIssues = 5,
    ResolvedIssues = 6,
    RegressedIssues = 7,
    ScheduledRun = 8,
    // DG-ON-014: On-Page report notifications ("notify me when ready") and sharing; persisted by name, so these values are additive
    OnPageReportReady = 9,
    OnPageReportFailed = 10,
    OnPageExportReady = 11,
    OnPageExportFailed = 12,
    OnPageReportShared = 13,
    // DG-OFF-011: backlink monitoring alert notifications (persisted by name). OFF-REMOVE-001: no longer produced; kept so existing
    // report_deliveries rows still read back.
    BacklinkAlert = 14,
    // DG-ON-017: a crawl stopped at the plan's pages-per-website limit (additive; persisted by name)
    CrawlLimitReached = 15,
    // DG-ON-018: crawl completion email report sent once a crawl (and its post-crawl analyses) reached a final state (additive; persisted by name)
    CrawlReport = 16
}

public enum ReportDeliveryStatus
{
    Pending = 0,
    Sent = 1,
    Failed = 2
}
