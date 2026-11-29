namespace SpocOrbit.Platform.Application.Ports.In;

/// <summary>
/// Aggregates the application services so MediatR handlers depend on a single seam
/// (mirrors the reference architecture's IServiceContainer). Feature tickets add their
/// service here and register it in Infrastructure DI.
/// </summary>
public interface IServiceContainer
{
    IAuthService AuthService { get; }
    IOrganizationService OrganizationService { get; }
    IPlanService PlanService { get; }
    IBillingService BillingService { get; }
    IEntitlementService EntitlementService { get; }
    IWebsiteService WebsiteService { get; }
    IWebsiteVerificationService WebsiteVerificationService { get; }
    ICrawlService CrawlService { get; }
    ISeoService SeoService { get; }
    IAccessibilityService AccessibilityService { get; }
    IProblemService ProblemService { get; }
    IFixService FixService { get; }
    IFixCenterService FixCenterService { get; }
    IVerificationService VerificationService { get; }
    IProblemResolutionService ProblemResolutionService { get; }
    IRegressionEngine RegressionEngine { get; }
    IReportingService ReportingService { get; }
    INotificationPreferenceService NotificationPreferenceService { get; }
    /// <summary>DG-ON-002: per-website crawl configuration.</summary>
    ICrawlConfigurationService CrawlConfigurationService { get; }
    /// <summary>DG-ON-002: crawl job detail and paged history.</summary>
    ICrawlHistoryService CrawlHistoryService { get; }
    /// <summary>DG-ON-003: page facts (extraction start, summary, overview, pages, elements).</summary>
    IPageFactsService PageFactsService { get; }
    /// <summary>DG-ON-004: Technical SEO and Indexability rule engine (rules, evaluation, summary, findings, analysis tabs, trends).</summary>
    ITechnicalSeoService TechnicalSeoService { get; }
    /// <summary>DG-ON-005: Metadata and Heading analysis (run, summary, pages, issues, issue detail, recommendations, export).</summary>
    IMetadataAnalysisService MetadataAnalysisService { get; }
    /// <summary>DG-ON-006: Content Quality and Page Relevance analysis (run, summary, pages, similarity, issues, evidence, history, status, export).</summary>
    IContentAnalysisService ContentAnalysisService { get; }
    /// <summary>DG-ON-007: Internal Link and Image analysis (run, summary, issues, links, images, issue detail, status, export).</summary>
    ILinksImagesService LinksImagesService { get; }
    /// <summary>BE-ON-008: Sitemap discovery, parsing and indexability validation (validate, summary, sitemaps, URLs, issues, issue detail, comparison).</summary>
    ISitemapAuditService SitemapAuditService { get; }
    /// <summary>BE-ON-009: Structured Data detection and validation (run, summary, issues, issue detail, status, pages, entities, entity detail).</summary>
    IStructuredDataService StructuredDataService { get; }
    /// <summary>BE-ON-010: keyword mapping management (map, update, archive, list, search, history, summary).</summary>
    IKeywordMappingService KeywordMappingService { get; }
    /// <summary>BE-ON-010: cannibalization candidates (run, list, detail, evidence, status, fix task).</summary>
    ICannibalizationService CannibalizationService { get; }
    /// <summary>BE-ON-011: page optimization recommendations (rule generation, CRUD, workflow, evidence, versions, bulk).</summary>
    IRecommendationService RecommendationService { get; }
    /// <summary>BE-ON-011: AI-assisted recommendation drafting, explanation and AI usage.</summary>
    IRecommendationAiService RecommendationAiService { get; }
    /// <summary>BE-ON-011: organization-level recommendation settings.</summary>
    IRecommendationSettingsService RecommendationSettingsService { get; }
    /// <summary>DG-ON-012: page performance and Core Web Vitals.</summary>
    IPerformanceService PerformanceService { get; }
    /// <summary>DG-ON-012 Flow 2: page-specific fix plans, checklist, history, progress and technical guides.</summary>
    IPerformanceFixPlanService PerformanceFixPlanService { get; }
    /// <summary>DG-ON-012 Flow 2: page re-audit, before/after comparison and improvement timeline.</summary>
    IPerformanceComparisonService PerformanceComparisonService { get; }
    IAuditSnapshotService AuditSnapshotService { get; }
    IAuditHistoryService AuditHistoryService { get; }
    IAuditScheduleService AuditScheduleService { get; }
    IAuditNotificationService AuditNotificationService { get; }
    IAuditRetentionService AuditRetentionService { get; }
    /// <summary>GAP-25: cleanup of the shared per-host pacing table (crawl_host_rate_slots).</summary>
    IHostRateSlotMaintenanceService HostRateSlotMaintenanceService { get; }
    /// <summary>DG-ON-014 Flow 1: On-Page SEO report configuration, creation, status, preview, sections, history and generation.</summary>
    IOnPageReportService OnPageReportService { get; }
    /// <summary>DG-ON-014 Flow 2: PDF/CSV export jobs, queue/history, authorized download, retry/cancel/archive and file retention.</summary>
    IOnPageReportExportService OnPageReportExportService { get; }
    /// <summary>DG-ON-014: report-ready / export-ready emails and sharing a report with teammates.</summary>
    IOnPageReportNotifier OnPageReportNotifier { get; }
    /// <summary>BE-ON-015: CMS connection management (create, update, test, enable/disable, disconnect, read).</summary>
    ICmsConnectionService CmsConnectionService { get; }
    /// <summary>BE-ON-015: CMS change application (eligibility, preview/diff, approval, queued publishing, status, audit, rollback).</summary>
    ICmsChangeService CmsChangeService { get; }
    /// <summary>BE-DASH-001: main dashboard aggregation (read-only).</summary>
    IDashboardService DashboardService { get; }
    /// <summary>DG-ON-XXX: automatic On-Page analyses after every completed crawl (scheduling and run processing).</summary>
    IPostCrawlAnalysisService PostCrawlAnalysisService { get; }
    /// <summary>DG-ON-017: On-Page SEO Settings (schedule, auto-run modules, scope, execution, notifications) and Run Crawl Now.</summary>
    IOnPageSettingsService OnPageSettingsService { get; }
    /// <summary>GAP-14: On-Page usage meter (plan limits for crawled pages, performance, AI, reports, CMS and keyword mappings).</summary>
    IOnPageUsageMeter OnPageUsageMeter { get; }
}
