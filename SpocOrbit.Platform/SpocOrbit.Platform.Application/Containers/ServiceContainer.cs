using SpocOrbit.Platform.Application.Ports.In;

namespace SpocOrbit.Platform.Application.Containers;

/// <summary>
/// Concrete aggregation of application services (the "in" side of the hexagon).
/// Services are injected by DI and surfaced to handlers via <see cref="IServiceContainer"/>.
/// </summary>
public sealed class ServiceContainer : IServiceContainer
{
    public ServiceContainer(IAuthService authService, IOrganizationService organizationService, IPlanService planService, IBillingService billingService, IEntitlementService entitlementService, IWebsiteService websiteService, IWebsiteVerificationService websiteVerificationService, ICrawlService crawlService, ISeoService seoService, IAccessibilityService accessibilityService, IProblemService problemService, IFixService fixService, IFixCenterService fixCenterService, IVerificationService verificationService, IProblemResolutionService problemResolutionService, IRegressionEngine regressionEngine, IReportingService reportingService, INotificationPreferenceService notificationPreferenceService, ICrawlConfigurationService crawlConfigurationService, ICrawlHistoryService crawlHistoryService, IPageFactsService pageFactsService, ITechnicalSeoService technicalSeoService, IMetadataAnalysisService metadataAnalysisService, IContentAnalysisService contentAnalysisService, ILinksImagesService linksImagesService, ISitemapAuditService sitemapAuditService, IStructuredDataService structuredDataService, IKeywordMappingService keywordMappingService, ICannibalizationService cannibalizationService, IRecommendationService recommendationService, IRecommendationAiService recommendationAiService, IRecommendationSettingsService recommendationSettingsService, IPerformanceService performanceService, IPerformanceFixPlanService performanceFixPlanService, IPerformanceComparisonService performanceComparisonService, IAuditSnapshotService auditSnapshotService, IAuditHistoryService auditHistoryService, IAuditScheduleService auditScheduleService, IAuditNotificationService auditNotificationService, IAuditRetentionService auditRetentionService, IOnPageReportService onPageReportService, IOnPageReportExportService onPageReportExportService, IOnPageReportNotifier onPageReportNotifier, ICmsConnectionService cmsConnectionService, ICmsChangeService cmsChangeService, IDashboardService dashboardService, IPostCrawlAnalysisService postCrawlAnalysisService, IOnPageSettingsService onPageSettingsService, IOnPageUsageMeter onPageUsageMeter, IHostRateSlotMaintenanceService hostRateSlotMaintenanceService)
    {
        AuthService = authService;
        OrganizationService = organizationService;
        PlanService = planService;
        BillingService = billingService;
        EntitlementService = entitlementService;
        WebsiteService = websiteService;
        WebsiteVerificationService = websiteVerificationService;
        CrawlService = crawlService;
        SeoService = seoService;
        AccessibilityService = accessibilityService;
        ProblemService = problemService;
        FixService = fixService;
        FixCenterService = fixCenterService;
        VerificationService = verificationService;
        ProblemResolutionService = problemResolutionService;
        RegressionEngine = regressionEngine;
        ReportingService = reportingService;
        NotificationPreferenceService = notificationPreferenceService;
        CrawlConfigurationService = crawlConfigurationService;
        CrawlHistoryService = crawlHistoryService;
        PageFactsService = pageFactsService;
        TechnicalSeoService = technicalSeoService;
        MetadataAnalysisService = metadataAnalysisService;
        ContentAnalysisService = contentAnalysisService;
        LinksImagesService = linksImagesService;
        SitemapAuditService = sitemapAuditService;
        StructuredDataService = structuredDataService;
        KeywordMappingService = keywordMappingService;
        CannibalizationService = cannibalizationService;
        RecommendationService = recommendationService;
        RecommendationAiService = recommendationAiService;
        RecommendationSettingsService = recommendationSettingsService;
        PerformanceService = performanceService;
        PerformanceFixPlanService = performanceFixPlanService;
        PerformanceComparisonService = performanceComparisonService;
        AuditSnapshotService = auditSnapshotService;
        AuditHistoryService = auditHistoryService;
        AuditScheduleService = auditScheduleService;
        AuditNotificationService = auditNotificationService;
        AuditRetentionService = auditRetentionService;
        HostRateSlotMaintenanceService = hostRateSlotMaintenanceService; // GAP-25
        OnPageReportService = onPageReportService;
        OnPageReportExportService = onPageReportExportService;
        OnPageReportNotifier = onPageReportNotifier;
        CmsConnectionService = cmsConnectionService;
        CmsChangeService = cmsChangeService;
        DashboardService = dashboardService;
        PostCrawlAnalysisService = postCrawlAnalysisService;
        OnPageSettingsService = onPageSettingsService; // DG-ON-017
        OnPageUsageMeter = onPageUsageMeter; // GAP-14
    }

    public IAuthService AuthService { get; }
    public IOrganizationService OrganizationService { get; }
    public IPlanService PlanService { get; }
    public IBillingService BillingService { get; }
    public IEntitlementService EntitlementService { get; }
    public IWebsiteService WebsiteService { get; }
    public IWebsiteVerificationService WebsiteVerificationService { get; }
    public ICrawlService CrawlService { get; }
    public ISeoService SeoService { get; }
    public IAccessibilityService AccessibilityService { get; }
    public IProblemService ProblemService { get; }
    public IFixService FixService { get; }
    public IFixCenterService FixCenterService { get; }
    public IVerificationService VerificationService { get; }
    public IProblemResolutionService ProblemResolutionService { get; }
    public IRegressionEngine RegressionEngine { get; }
    public IReportingService ReportingService { get; }
    public INotificationPreferenceService NotificationPreferenceService { get; }
    public ICrawlConfigurationService CrawlConfigurationService { get; }
    public ICrawlHistoryService CrawlHistoryService { get; }
    public IPageFactsService PageFactsService { get; }
    public ITechnicalSeoService TechnicalSeoService { get; }
    public IMetadataAnalysisService MetadataAnalysisService { get; }
    public IContentAnalysisService ContentAnalysisService { get; }
    public ILinksImagesService LinksImagesService { get; }
    public ISitemapAuditService SitemapAuditService { get; }
    public IStructuredDataService StructuredDataService { get; }
    public IKeywordMappingService KeywordMappingService { get; }
    public ICannibalizationService CannibalizationService { get; }
    public IRecommendationService RecommendationService { get; }
    public IRecommendationAiService RecommendationAiService { get; }
    public IRecommendationSettingsService RecommendationSettingsService { get; }
    public IPerformanceService PerformanceService { get; }
    public IPerformanceFixPlanService PerformanceFixPlanService { get; }
    public IPerformanceComparisonService PerformanceComparisonService { get; }
    public IAuditSnapshotService AuditSnapshotService { get; }
    public IAuditHistoryService AuditHistoryService { get; }
    public IAuditScheduleService AuditScheduleService { get; }
    public IAuditNotificationService AuditNotificationService { get; }
    public IAuditRetentionService AuditRetentionService { get; }
    public IHostRateSlotMaintenanceService HostRateSlotMaintenanceService { get; }
    public IOnPageReportService OnPageReportService { get; }
    public IOnPageReportExportService OnPageReportExportService { get; }
    public IOnPageReportNotifier OnPageReportNotifier { get; }
    public ICmsConnectionService CmsConnectionService { get; }
    public ICmsChangeService CmsChangeService { get; }
    public IDashboardService DashboardService { get; }
    public IPostCrawlAnalysisService PostCrawlAnalysisService { get; }
    public IOnPageSettingsService OnPageSettingsService { get; }
    public IOnPageUsageMeter OnPageUsageMeter { get; }
}
