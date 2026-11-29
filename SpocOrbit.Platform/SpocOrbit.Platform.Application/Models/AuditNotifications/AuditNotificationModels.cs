namespace SpocOrbit.Platform.Application.Models.AuditNotifications;

// DG-ON-013 Flow 2: audit and issue-lifecycle notifications. Preferences live on the existing notification_preferences row;
// deliveries and their dedupe live on the existing report_deliveries table (no second notification system).

public sealed class AuditNotificationPreferenceRow
{
    public bool EmailEnabled { get; set; } = true;
    public bool InAppEnabled { get; set; } = true;
    public bool AuditCompleted { get; set; } = true;
    public bool AuditPartial { get; set; } = true;
    public bool AuditFailed { get; set; } = true;
    public bool NewIssues { get; set; } = true;
    public bool ResolvedIssues { get; set; } = true;
    public bool RegressedIssues { get; set; } = true;
    public bool ScheduledRun { get; set; }
    public bool WeeklyReportEnabled { get; set; } = true;
    /// <summary>DG-ON-017: crawl stopped at the plan page limit.</summary>
    public bool CrawlLimitReached { get; set; } = true;
    /// <summary>DG-ON-018: email the crawl report after a scheduled crawl (off by default).</summary>
    public bool ReportOnScheduledCompletion { get; set; }
    /// <summary>DG-ON-018: email the crawl report after a manual crawl (off by default).</summary>
    public bool ReportOnManualCompletion { get; set; }
}

/// <param name="CrawlLimitReached">DG-ON-017 (additive, optional): omitted by older clients, which keeps it on.</param>
/// <param name="ReportOnScheduledCompletion">DG-ON-018 (additive, optional): null on input keeps the saved value; always set on output.</param>
/// <param name="ReportOnManualCompletion">DG-ON-018 (additive, optional): null on input keeps the saved value; always set on output.</param>
public sealed record AuditNotificationPreferencesDto(
    bool EmailEnabled, bool InAppEnabled, bool AuditCompleted, bool AuditPartial, bool AuditFailed,
    bool NewIssues, bool ResolvedIssues, bool RegressedIssues, bool ScheduledRun, bool WeeklySummary,
    bool CrawlLimitReached = true, bool? ReportOnScheduledCompletion = null, bool? ReportOnManualCompletion = null);

// ---- DG-ON-018: crawl completion email report ----

/// <summary>DG-ON-018: the final outcome a crawl report describes (derived from the persisted job and post-crawl run, never stored).</summary>
public enum CrawlReportOutcome
{
    Completed,
    Partial,
    /// <summary>Stopped at the configured time or page cap (not the plan limit).</summary>
    Stopped,
    StoppedAtPlanLimit,
    Failed
}

/// <summary>DG-ON-018: issue totals and score of the job's audit snapshot (seo_audit_snapshots); null when the job has no snapshot.</summary>
public sealed class CrawlReportSummaryRow
{
    public int TotalIssues { get; set; }
    public int CriticalIssues { get; set; }
    public int HighIssues { get; set; }
    public int MediumIssues { get; set; }
    public int LowIssues { get; set; }
    public decimal? OverallScore { get; set; }
}

/// <summary>
/// GAP-16: one issue type (rule) of the job's own audit snapshot (seo_audit_snapshot_issues), aggregated over its findings.
/// <c>Severity</c> is the worst finding severity of the rule; <c>AffectedPages</c> counts distinct page URLs (0 for site-wide findings).
/// </summary>
public sealed class CrawlReportTopIssueRow
{
    public string RuleCode { get; set; } = "";
    public int Severity { get; set; }
    public int AffectedPages { get; set; }
    public int Occurrences { get; set; }
}

/// <summary>GAP-16: one "Top issues" line of the crawl email: readable rule title, severity label (High/Medium/Low) and affected pages.</summary>
public sealed record CrawlReportTopIssueLine(string Title, string Severity, int AffectedPages);

/// <summary>
/// DG-ON-018: one selected post-crawl module and what actually happened to it for this crawl. <c>Detail</c> carries the module's own
/// persisted results (pages, issues, score) when it completed, or the reason it was skipped; null when there is nothing reliable to show.
/// </summary>
public sealed record CrawlReportModuleLine(string Name, string Status, string? Detail = null)
{
    public const string Completed = "Completed";
    public const string CompletedWithErrors = "Completed with errors";
    public const string Processing = "Still processing";
    public const string Started = "Started";
    public const string Skipped = "Skipped";
    public const string Failed = "Failed";
    public const string NotRun = "Not run";
}

/// <summary>
/// DG-ON-018: the latest run of one module for a crawl job, read from that module's own run table. Columns are generic so one query can
/// cover every module: <c>Extra1</c>/<c>Extra2</c>/<c>Score</c> mean different things per module (see AuditNotificationService.ModuleDetail).
/// </summary>
public sealed class CrawlModuleResultRow
{
    public string Module { get; set; } = "";
    public string Status { get; set; } = "";
    public int? PagesAnalyzed { get; set; }
    public int? Issues { get; set; }
    public int? Extra1 { get; set; }
    public int? Extra2 { get; set; }
    public decimal? Score { get; set; }

    /// <summary>GAP-08: when the module's run finished (null while it is still queued or running).</summary>
    public DateTimeOffset? CompletedAt { get; set; }
}

/// <summary>
/// DG-ON-018: everything the crawl report email shows, built only from the finalized job's persisted data. Nullable metrics were not
/// recorded for this job (older crawls) and are shown as unavailable; <see cref="Summary"/> is null when no snapshot exists.
/// <see cref="Lifecycle"/> holds this crawl's new / resolved / regressed issue counts (null for a failed crawl).
/// GAP-16: <see cref="TopIssues"/> holds up to five issue types of this job's own snapshot (null or empty: the section is left out).
/// </summary>
public sealed record CrawlReportModel(
    string WebsiteName,
    string WebsiteUrl,
    Guid CrawlJobId,
    bool Scheduled,
    CrawlReportOutcome Outcome,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int PagesDiscovered,
    int? UniqueEligibleUrls,
    int PagesFetched,
    int PagesFailed,
    int? DuplicateUrls,
    int? PagesSkippedByPlanLimit,
    int? PageLimit,
    CrawlReportSummaryRow? Summary,
    IReadOnlyList<CrawlReportModuleLine> Modules,
    string? ReportUrl,
    string? SettingsUrl,
    SpocOrbit.Platform.Application.Models.AuditHistory.LifecycleCountsRow? Lifecycle = null,
    IReadOnlyList<CrawlReportTopIssueLine>? TopIssues = null);

public sealed class RetryableDeliveryRow
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid UserId { get; set; }
    public string ReportType { get; set; } = "";
    public string DedupKey { get; set; } = "";
    public string Email { get; set; } = "";
    public string? DisplayName { get; set; }
    public int AttemptCount { get; set; }
}

public sealed class AuditNotificationHistoryRow
{
    public Guid Id { get; set; }
    public Guid WebsiteId { get; set; }
    public Guid UserId { get; set; }
    public string ReportType { get; set; } = "";
    public int Status { get; set; }
    public string? Error { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>A delivery attempt, without the recipient's address (PII stays out of the API).</summary>
public sealed record AuditNotificationHistoryDto(
    Guid Id, Guid WebsiteId, Guid UserId, string EventType, string Status, int Attempts, string? Error,
    bool RetryPending, DateTimeOffset? SentAt, DateTimeOffset CreatedAt);
