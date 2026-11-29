namespace SpocOrbit.Platform.Domain.Constants;

/// <summary>
/// Stable entitlement feature codes checked by the (future) entitlement engine.
/// Declared in the foundation so every module references the same identifiers.
/// </summary>
public static class FeatureCodes
{
    public const string MaxWebsites = "max_websites";
    public const string MaxPagesPerWebsite = "max_pages_per_website";
    public const string MaxTeamMembers = "max_team_members";
    /// <summary>BILL-XXX: crawl jobs (manual and scheduled) per UTC month. Limits live in plan_features (V004).</summary>
    public const string MonthlyScans = "monthly_scans";
    /// <summary>BILL-XXX: external API access. Plan switch seeded in V004; no API-key surface exists yet, so nothing gates on it today.</summary>
    public const string ApiAccess = "api_access";
    public const string CrawlFrequencyDaily = "crawl_frequency_daily";
    /// <summary>DG-ON-013 F2: maximum audit retention (days) the plan allows; a pure limit, never metered.</summary>
    public const string AuditRetentionDays = "audit_retention_days";
    public const string GithubIntegration = "integration_github";
    public const string AzureDevOpsIntegration = "integration_azuredevops";
    /// <summary>BE-A11Y-001: automated accessibility (axe-core) scanning during crawls.</summary>
    public const string AccessibilityScan = "accessibility_scan";
    /// <summary>BE-ON-011: monthly AI credits for On-Page SEO recommendation drafting (resets each UTC month). Limits live in plan_features.</summary>
    public const string OnPageAiCredits = "onpage_ai_credits";
    /// <summary>DG-ON-012: monthly page performance measurements (one per page and device; resets each UTC month). Limits live in plan_features (V045).</summary>
    public const string OnPagePerformancePages = "onpage_performance_pages";
    /// <summary>DG-ON-014: monthly On-Page SEO report generations (resets each UTC month). Limits live in plan_features (V049).</summary>
    public const string OnPageReportsPerMonth = "onpage_reports_per_month";
    /// <summary>DG-ON-014 Flow 2: monthly On-Page report export jobs (PDF/CSV; resets each UTC month). Limits live in plan_features (V050).</summary>
    public const string OnPageReportExportsPerMonth = "onpage_report_exports_per_month";
    /// <summary>BE-ON-015: CMS change application (connections, preview, approval, publishing). Plan switch; limits live in plan_features (V051).</summary>
    public const string OnPageCmsIntegration = "onpage_cms_integration";
    /// <summary>BE-ON-015: monthly CMS changes queued for publishing (resets each UTC month). Limits live in plan_features (V051).</summary>
    public const string OnPageCmsChangesPerMonth = "onpage_cms_changes_per_month";
    /// <summary>GAP-14: crawled pages per UTC month across all crawls of the organization (resets each month). Limits live in plan_features (V090).</summary>
    public const string OnPagePagesPerMonth = "onpage_pages_per_month";
    /// <summary>GAP-14: active keyword-to-page mappings across the organization (live count; archiving frees a slot). Limits live in plan_features (V090).</summary>
    public const string OnPageKeywordMappings = "onpage_keyword_mappings";
    /// <summary>
    /// PLAN-FREE-001: notification and report emails (audit/crawl notifications, crawl reports, weekly reports, report sharing)
    /// sent through the paid email provider. Plan switch; Free is disabled (V088). Account emails (verification,
    /// password reset, invitations, billing) are never gated by this feature.
    /// </summary>
    public const string EmailNotifications = "email_notifications";
}
