namespace SpocOrbit.Platform.Application.Models.Crawl;

// DG-ON-017: On-Page SEO Settings page. One read model composed from the existing crawl configuration (seo_audit_configurations),
// schedule (crawl_schedules), post-crawl module selection, caller's notification preferences and plan entitlements.

/// <summary>DG-ON-017: values of crawl_settings_events.event_type.</summary>
public static class CrawlSettingsEventTypes
{
    public const string SettingsUpdated = "SettingsUpdated";
    public const string ScheduleEnabled = "ScheduleEnabled";
    public const string ScheduleDisabled = "ScheduleDisabled";
    public const string RunNowRequested = "RunNowRequested";
}

/// <summary>DG-ON-017: product defaults shown when a website has never saved a schedule (Weekly, Monday 02:00, UTC).</summary>
public static class OnPageSettingsDefaults
{
    public const string Frequency = "Weekly";
    public const int DayOfWeek = 1;
    /// <summary>GAP-30: day used when a Monthly schedule is chosen without a saved day of month.</summary>
    public const int DayOfMonth = 1;
    public const string TimeOfDay = "02:00";
    public const string Timezone = "UTC";
}

// ---- read model ----

/// <summary>
/// Schedule section. <c>TimeOfDay</c> is "HH:mm" in <c>Timezone</c>; <c>NextRunAt</c> is UTC (null when disabled).
/// GAP-30: <c>DayOfMonth</c> (1-28) is set only for Monthly.
/// </summary>
public sealed record OnPageScheduleSettingsDto(
    bool Enabled, string Frequency, int? DayOfWeek, string TimeOfDay, string Timezone,
    DateTimeOffset? NextRunAt, DateTimeOffset? LastRunAt, string? LastRunStatus, int? DayOfMonth = null);

/// <summary>
/// One registry module. <c>Available</c> = can be selected and will run when selected; <c>Entitled</c> = the plan feature the module
/// enforces is enabled (always true without a feature); <c>Reason</c> explains why a module is not selectable or not entitled.
/// </summary>
public sealed record AutoRunModuleDto(
    string Code, string Name, string Description, int Order, bool Selectable, bool Selected, bool AlwaysOn, bool Available,
    bool Entitled, bool RequiresPageFacts, IReadOnlyList<string> DependsOn, string? FeatureCode, bool DefaultEnabled, string? Reason);

/// <summary>Crawl scope. <c>RespectRobotsTxt</c> is always true (no bypass through this API).</summary>
public sealed record CrawlScopeSettingsDto(
    string SourceMode, string WebsiteUrl, string? SitemapUrl, int MaxPages, int MaxDepth,
    IReadOnlyList<string> IncludePatterns, IReadOnlyList<string> ExcludePatterns, bool RespectRobotsTxt);

/// <summary>Execution behaviour. <c>AvoidOverlappingJobs</c> and <c>StopAtPlanLimit</c> are always enforced (read-only true).</summary>
public sealed record CrawlExecutionSettingsDto(
    bool SkipUnchangedPages, bool AvoidOverlappingJobs, bool RetryFailedPages, int MaxRetries, bool StopAtPlanLimit);

/// <summary>Server and plan bounds the page validates against. <c>PlanPageLimit</c> null = no plan limit resolved.</summary>
public sealed record CrawlSettingsLimitsDto(
    long? PlanPageLimit, int ServerMaxPages, int ServerMaxDepth, int ServerMaxRetries, int MaxUrlPatterns, bool DailyAllowed);

/// <summary>
/// The caller's own notification choices (notification_preferences is per organization member). DG-ON-018 (additive):
/// <c>CrawlPartial</c> maps to the existing audit_partial toggle; <c>ReportOnScheduledCompletion</c> / <c>ReportOnManualCompletion</c>
/// opt the caller in to the crawl completion email report (off by default). Recipient lists are never exposed.
/// </summary>
public sealed record CrawlNotificationSettingsDto(
    bool CrawlCompleted, bool CrawlFailed, bool LimitReached,
    bool CrawlPartial, bool ReportOnScheduledCompletion, bool ReportOnManualCompletion);

public sealed record OnPageSettingsDto(
    Guid WebsiteId,
    bool HasSavedSettings,
    OnPageScheduleSettingsDto Schedule,
    IReadOnlyList<AutoRunModuleDto> Modules,
    CrawlScopeSettingsDto Scope,
    CrawlExecutionSettingsDto Execution,
    CrawlSettingsLimitsDto Limits,
    CrawlNotificationSettingsDto Notifications);

/// <summary>Result of Run Crawl Now. <c>AlreadyRunning</c> = an active crawl existed and was returned instead of creating one.</summary>
public sealed record RunCrawlNowDto(Guid JobId, string Status, bool AlreadyRunning);

// ---- inputs (an omitted section or field keeps its saved value) ----

/// <summary>GAP-30: <c>DayOfMonth</c> (1-28) is required for Monthly and ignored otherwise.</summary>
public sealed record OnPageScheduleInput(bool Enabled, string? Frequency, int? DayOfWeek, string? TimeOfDay, string? Timezone,
    int? DayOfMonth = null);

public sealed record CrawlScopeInput(
    string? SourceMode, string? SitemapUrl, int? MaxPages, int? MaxDepth,
    IReadOnlyList<string>? IncludePatterns, IReadOnlyList<string>? ExcludePatterns, bool? RespectRobotsTxt);

public sealed record CrawlExecutionInput(bool? SkipUnchangedPages, bool? RetryFailedPages, int? MaxRetries);

/// <summary>Null keeps the saved value. DG-ON-018 adds the optional partial and crawl-report toggles.</summary>
public sealed record CrawlNotificationInput(
    bool? CrawlCompleted, bool? CrawlFailed, bool? LimitReached,
    bool? CrawlPartial = null, bool? ReportOnScheduledCompletion = null, bool? ReportOnManualCompletion = null);

public sealed record SaveOnPageSettingsInput(
    OnPageScheduleInput? Schedule,
    IReadOnlyList<string>? Modules,
    CrawlScopeInput? Scope,
    CrawlExecutionInput? Execution,
    CrawlNotificationInput? Notifications);

// ---- persistence ----

/// <summary>
/// DG-ON-017: everything <c>ICrawlSettingsRepository.SaveAsync</c> writes in one transaction: the website's configuration (settings
/// columns only on update; <c>Defaults</c> fill the remaining columns on insert), its schedule (null = untouched) and the audit events.
/// </summary>
public sealed record CrawlSettingsSave(
    Guid OrganizationId,
    Guid WebsiteId,
    Guid ConfigurationId,
    Guid ActorUserId,
    CrawlLimitsDto Defaults,
    string RuleSetVersion,
    int MaxPages,
    int MaxDepth,
    bool DiscoverHomepage,
    bool DiscoverSitemap,
    string CrawlSourceMode,
    string? SitemapUrl,
    string IncludePatternsJson,
    string ExcludePatternsJson,
    string? PostCrawlModulesJson,
    bool SkipUnchangedPages,
    bool RetryFailedPages,
    int MaxPageRetries,
    CrawlScheduleSettingsSave? Schedule,
    string? PreviousJson,
    string NewJson,
    string? ScheduleEventType);

/// <summary>DG-ON-017: the website's crawl_schedules row as saved from the Settings page (page scope is left as it is).</summary>
public sealed record CrawlScheduleSettingsSave(
    Guid ScheduleId, int Frequency, bool Enabled, string Timezone, int? DayOfWeek, TimeSpan TimeOfDay, DateTimeOffset? NextRunAt,
    int? DayOfMonth = null);
