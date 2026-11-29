import { Routes, Route, Navigate, useLocation } from 'react-router-dom';
import { ProtectedRoute } from '../auth/ProtectedRoute';
import { AppShell } from '../components/AppShell';
import { LoginPage } from '../features/auth/LoginPage';
import { RegisterPage } from '../features/auth/RegisterPage';
import { ForgotPasswordPage } from '../features/auth/ForgotPasswordPage';
import { ResetPasswordPage } from '../features/auth/ResetPasswordPage';
import { VerifyEmailPage } from '../features/auth/VerifyEmailPage';
import { ResendVerificationPage } from '../features/auth/ResendVerificationPage';
import { EmailVerifiedSuccessPage } from '../features/auth/EmailVerifiedSuccessPage';
import { EMAIL_VERIFIED_PATH } from '../features/auth/emailVerifiedContent';
import { ChangePasswordPage } from '../features/auth/ChangePasswordPage';
import { DashboardPage } from '../features/dashboard/DashboardPage';
import { CreateOrganizationPage } from '../features/organization/CreateOrganizationPage';
import { MembersPage } from '../features/organization/MembersPage';
import { NotFoundPage } from './NotFoundPage';
import { PlaceholderPage } from './PlaceholderPage';
import { BillingPage } from '../features/billing/BillingPage';
import { WebsitesPage } from '../features/websites/WebsitesPage';
import { SeoPage } from '../features/seo/SeoPage';
import { SeoIssuesPage } from '../features/seo/SeoIssuesPage';
import { OnPageOverviewPage } from '../features/onpage/OnPageOverviewPage';
import { CrawlHistoryPage } from '../features/onpage/CrawlHistoryPage';
import { CrawlDiscoveryPage } from '../features/onpage/CrawlDiscoveryPage';
import { PageFactsPage } from '../features/onpage/PageFactsPage';
import { PageFactsDetailPage } from '../features/onpage/PageFactsDetailPage';
import { TechnicalSeoPage } from '../features/onpage/TechnicalSeoPage';
import { MetadataHeadingPage } from '../features/onpage/MetadataHeadingPage';
import { MetadataIssueDetailPage } from '../features/onpage/MetadataIssueDetailPage';
import { ContentQualityPage } from '../features/onpage/ContentQualityPage';
import { ContentQualityIssueDetailPage } from '../features/onpage/ContentQualityIssueDetailPage';
import { LinksImagesPage } from '../features/onpage/LinksImagesPage';
import { LinksImagesIssueDetailPage } from '../features/onpage/LinksImagesIssueDetailPage';
import { SitemapsPage } from '../features/onpage/SitemapsPage';
import { SitemapDetailPage } from '../features/onpage/SitemapDetailPage';
import { SitemapIssueDetailPage } from '../features/onpage/SitemapIssueDetailPage';
import { StructuredDataPage } from '../features/onpage/StructuredDataPage';
import { StructuredDataIssueDetailPage } from '../features/onpage/StructuredDataIssueDetailPage';
import { StructuredDataEntityDetailPage } from '../features/onpage/StructuredDataEntityDetailPage';
import { KeywordMappingPage } from '../features/onpage/KeywordMappingPage';
import { KeywordMappingCandidateDetailPage } from '../features/onpage/KeywordMappingCandidateDetailPage';
import { RecommendationsPage } from '../features/onpage/RecommendationsPage';
import { RecommendationDetailPage } from '../features/onpage/RecommendationDetailPage';
import { RecommendationFormPage } from '../features/onpage/RecommendationFormPage';
import { PerformancePage } from '../features/onpage/PerformancePage';
import { AuditMonitoringPage } from '../features/onpage/AuditMonitoringPage';
import { AuditHistoryPage } from '../features/onpage/AuditHistoryPage';
import { AuditSnapshotPage } from '../features/onpage/AuditSnapshotPage';
import { CompareAuditsPage } from '../features/onpage/CompareAuditsPage';
import { ComparisonDetailPage } from '../features/onpage/ComparisonDetailPage';
import { IssueLifecyclePage } from '../features/onpage/IssueLifecyclePage';
import { IssueLifecycleDetailPage } from '../features/onpage/IssueLifecycleDetailPage';
import { AuditSchedulesPage } from '../features/onpage/AuditSchedulesPage';
import { ONPAGE_SETTINGS_PATH } from '../features/onpage/lib';
import { AuditScheduleDetailPage } from '../features/onpage/AuditScheduleDetailPage';
import { AuditNotificationsPage } from '../features/onpage/AuditNotificationsPage';
import { AuditNotificationHistoryPage } from '../features/onpage/AuditNotificationHistoryPage';
import { AuditRetentionPage } from '../features/onpage/AuditRetentionPage';
import { CleanupStatusPage } from '../features/onpage/CleanupStatusPage';
import { CleanupHistoryPage } from '../features/onpage/CleanupHistoryPage';
import { PerformanceDetailPage } from '../features/onpage/PerformanceDetailPage';
import { PageRecommendationsPage } from '../features/onpage/performance/fixplan/PageRecommendationsPage';
import { FixPlansPage } from '../features/onpage/performance/fixplan/FixPlansPage';
import { FixPlanDetailPage } from '../features/onpage/performance/fixplan/FixPlanDetailPage';
import { ImplementationGuidePage } from '../features/onpage/performance/fixplan/ImplementationGuidePage';
import { ImplementationHistoryPage } from '../features/onpage/performance/fixplan/ImplementationHistoryPage';
import { PerformanceComparisonPage } from '../features/onpage/performance/fixplan/PerformanceComparisonPage';
import { ImprovementHistoryPage } from '../features/onpage/performance/fixplan/ImprovementHistoryPage';
import { OnPageReportsPage } from '../features/onpage/reports/OnPageReportsPage';
import { CreateOnPageReportPage } from '../features/onpage/reports/CreateOnPageReportPage';
import { OnPageReportPage } from '../features/onpage/reports/OnPageReportPage';
import { OnPageExportsPage } from '../features/onpage/reports/OnPageExportsPage';
import { CmsOverviewPage } from '../features/onpage/cms/CmsOverviewPage';
import { ConnectCmsPage } from '../features/onpage/cms/ConnectCmsPage';
import { CmsConnectionsPage } from '../features/onpage/cms/CmsConnectionsPage';
import { CmsConnectionDetailPage } from '../features/onpage/cms/CmsConnectionDetailPage';
import { CmsRecommendationsPage } from '../features/onpage/cms/CmsRecommendationsPage';
import { CmsPreviewPage } from '../features/onpage/cms/CmsPreviewPage';
import { CmsApprovalPage } from '../features/onpage/cms/CmsApprovalPage';
import { CmsProgressPage } from '../features/onpage/cms/CmsProgressPage';
import { CmsResultsPage } from '../features/onpage/cms/CmsResultsPage';
import { OnPageSettingsPage } from '../features/onpage/OnPageSettingsPage';
import { CmsRollbackPage } from '../features/onpage/cms/CmsRollbackPage';
import { CmsAuditPage } from '../features/onpage/cms/CmsAuditPage';
import { AccessibilityPage } from '../features/accessibility/AccessibilityPage';
import { AccessibilityWebsitePage } from '../features/accessibility/AccessibilityWebsitePage';
import { AccessibilityIssuePage } from '../features/accessibility/AccessibilityIssuePage';
import { AccessibilityPagesPage } from '../features/accessibility/AccessibilityPagesPage';
import { ProblemDashboardPage } from '../features/problems/ProblemDashboardPage';
import { ProblemDetailPage } from '../features/problems/ProblemDetailPage';
import { WebsiteProblemsRedirect } from '../features/problems/WebsiteProblemsRedirect';
import { FixCenterPage } from '../features/fixes/FixCenterPage';
import { FixGroupPage } from '../features/fixes/FixGroupPage';
import { GuidedFixPage } from '../features/fixes/GuidedFixPage';
import { MonitoringHistoryPage } from '../features/monitoring/MonitoringHistoryPage';
import { ReportsPage } from '../features/monitoring/ReportsPage';
import { NotificationSettingsPage } from '../features/monitoring/NotificationSettingsPage';
import { useDocumentTitle } from '../hooks/useDocumentTitle';
import { PublicLayout } from '../components/PublicLayout';
import { FEATURES_PATH, ONPAGE_FEATURE_PATH, OFFPAGE_FEATURE_PATH, AI_GROWTH_FEATURE_PATH, SEO_REPORTING_FEATURE_PATH, INTEGRATIONS_PATH, PRICING_PATH, ABOUT_PATH, CONTACT_PATH, BLOG_PATH, CASE_STUDIES_PATH, HELP_PATH, SECURITY_PATH, PRIVACY_PATH, LEGACY_PRIVACY_PATH, TERMS_PATH, COOKIE_POLICY_PATH, LEGACY_COOKIE_PATH, REFUND_POLICY_PATH, LEGACY_REFUND_PATH, SITEMAP_PATH, SERVER_ERROR_PATH, MAINTENANCE_PATH, PUBLIC_PLACEHOLDERS } from '../components/publicNav';
import { PricingPage } from '../features/pricing/PricingPage';
import { HomePage } from '../features/home/HomePage';
import { AboutPage } from '../features/about/AboutPage';
import { ContactPage } from '../features/contact/ContactPage';
import { BlogPage } from '../features/blog/BlogPage';
import { BlogArticlePlaceholder } from '../features/blog/BlogArticlePlaceholder';
import { CaseStudiesPage } from '../features/casestudies/CaseStudiesPage';
import { CaseStudyDetailPlaceholder } from '../features/casestudies/CaseStudyDetailPlaceholder';
import { HelpCenterPage } from '../features/help/HelpCenterPage';
import { HelpArticlePlaceholder } from '../features/help/HelpArticlePlaceholder';
import { OnPageSeoFeaturePage } from '../features/marketing/OnPageSeoFeaturePage';
import { OffPageSeoFeaturePage } from '../features/marketing/OffPageSeoFeaturePage';
import { AiGrowthFeaturePage } from '../features/marketing/AiGrowthFeaturePage';
import { PlatformFeaturesPage } from '../features/marketing/PlatformFeaturesPage';
import { SeoReportingFeaturePage } from '../features/marketing/SeoReportingFeaturePage';
import { IntegrationsPage } from '../features/integrations/IntegrationsPage';
import { SecurityTrustPage } from '../features/security/SecurityTrustPage';
import { PrivacyPolicyPage } from '../features/legal/PrivacyPolicyPage';
import { TermsPage } from '../features/legal/TermsPage';
import { CookiePolicyPage } from '../features/legal/CookiePolicyPage';
import { RefundPolicyPage } from '../features/legal/RefundPolicyPage';
import { SitemapPage } from '../features/sitemap/SitemapPage';
import { ServerErrorPage } from '../features/servererror/ServerErrorPage';
import { MaintenancePage } from '../features/maintenance/MaintenancePage';
import { MaintenanceGate } from '../features/maintenance/MaintenanceGate';
import { PublicPlaceholderPage } from './PublicPlaceholderPage';
import { DASHBOARD_PATH } from './paths';

/** Central route table. Protected routes render inside the neumorphic app shell. */
export function AppRoutes() {
  useDocumentTitle();
  return (
    // FE-MNT-001: while the backend reports maintenance, non-permitted routes go to MAINTENANCE_PATH.
    <MaintenanceGate>
    <Routes>
      {/* AUTH-002: public so the emailed link works signed out or in another browser. */}
      <Route path="/verify-email/resend" element={<ResendVerificationPage />} />
      {/* FE-HOME-001: public marketing site. Outside ProtectedRoute so it never waits for or requires a session. */}
      <Route element={<PublicLayout />}>
        <Route path="/" element={<HomePage />} />
        {/* FE-AUTH-FP-001: Forgot Password now renders with the shared public header and footer (was AuthShell). */}
        <Route path="/forgot-password" element={<ForgotPasswordPage />} />
        {/* FE-AUTH-RP-001: Set a New Password renders with the shared public header and footer (was AuthShell). */}
        <Route path="/reset-password" element={<ResetPasswordPage />} />
        {/* FE-LOGIN-001: sign-in uses the shared public header and footer. */}
        <Route path="/login" element={<LoginPage />} />
        {/* FE-REG-001: sign-up uses the shared public header and footer (was AuthShell). */}
        <Route path="/register" element={<RegisterPage />} />
        {/* AUTH-002: Email Verification Success. Shared header/footer, but signed-in only (ProtectedRoute keeps the return path). */}
        <Route element={<ProtectedRoute />}>
          <Route path={EMAIL_VERIFIED_PATH} element={<EmailVerifiedSuccessPage />} />
        </Route>
        {/* AUTH-002: Verify Your Email (pending state and emailed-link target) uses the shared public header and footer. */}
        <Route path="/verify-email" element={<VerifyEmailPage />} />
        {/* AUTH-002: the old Check Your Email route now lives on /verify-email; kept for existing links and bookmarks. */}
        <Route path="/verify-email/sent" element={<Navigate to="/verify-email" replace />} />
        {/* FE-MKT-004: public Platform Features overview page. */}
        <Route path={FEATURES_PATH} element={<PlatformFeaturesPage />} />
        {/* FE-MKT-001: public On-Page SEO feature page. */}
        <Route path={ONPAGE_FEATURE_PATH} element={<OnPageSeoFeaturePage />} />
        <Route path={OFFPAGE_FEATURE_PATH} element={<OffPageSeoFeaturePage />} />
        {/* FE-MKT-003: public AI Growth Manager feature page. */}
        <Route path={AI_GROWTH_FEATURE_PATH} element={<AiGrowthFeaturePage />} />
        {/* FE-MKT-005: public SEO Reporting feature page. */}
        <Route path={SEO_REPORTING_FEATURE_PATH} element={<SeoReportingFeaturePage />} />
        {/* FE-INT-001: public Integrations page. */}
        <Route path={INTEGRATIONS_PATH} element={<IntegrationsPage />} />
        {/* FE-PRICE-001: public Pricing & Plans page. */}
        <Route path={PRICING_PATH} element={<PricingPage />} />
        {/* FE-ABOUT-001: public About SpocOrbit page (replaces the /about placeholder). */}
        <Route path={ABOUT_PATH} element={<AboutPage />} />
        {/* FE-CONTACT-001: public Contact Us page (replaces the /contact placeholder). */}
        <Route path={CONTACT_PATH} element={<ContactPage />} />
        {/* FE-BLOG-001: public SEO Resources & Blog page (replaces the /blog placeholder); article pages are placeholders until a detail story ships. */}
        <Route path={BLOG_PATH} element={<BlogPage />} />
        <Route path={`${BLOG_PATH}/:slug`} element={<BlogArticlePlaceholder />} />
        {/* FE-CASE-001: public Case Studies page (replaces the /case-studies placeholder); detail pages are placeholders until a detail story ships. */}
        <Route path={CASE_STUDIES_PATH} element={<CaseStudiesPage />} />
        <Route path={`${CASE_STUDIES_PATH}/:slug`} element={<CaseStudyDetailPlaceholder />} />
        {/* FE-HELP-001: public Help Center (replaces the /help placeholder); article pages are placeholders until a detail story ships. */}
        <Route path={HELP_PATH} element={<HelpCenterPage />} />
        <Route path={`${HELP_PATH}/articles/:slug`} element={<HelpArticlePlaceholder />} />
        {/* FE-SEC-001: public Security & Trust page (replaces the /security placeholder). */}
        <Route path={SECURITY_PATH} element={<SecurityTrustPage />} />
        {/* FE-LEGAL-001: public Privacy Policy page (replaces the /privacy placeholder); old /privacy links redirect. */}
        <Route path={PRIVACY_PATH} element={<PrivacyPolicyPage />} />
        <Route path={LEGACY_PRIVACY_PATH} element={<Navigate to={PRIVACY_PATH} replace />} />
        {/* FE-LEGAL-002: public Terms & Conditions page (replaces the /terms placeholder). */}
        <Route path={TERMS_PATH} element={<TermsPage />} />
        {/* FE-LEGAL-003: public Cookie Policy page (replaces the /cookies placeholder); old /cookies links redirect. */}
        <Route path={COOKIE_POLICY_PATH} element={<CookiePolicyPage />} />
        <Route path={LEGACY_COOKIE_PATH} element={<Navigate to={COOKIE_POLICY_PATH} replace />} />
        {/* FE-LEGAL-004: public Refund Policy page (replaces the /refund placeholder); old /refund links redirect. */}
        <Route path={REFUND_POLICY_PATH} element={<RefundPolicyPage />} />
        <Route path={LEGACY_REFUND_PATH} element={<Navigate to={REFUND_POLICY_PATH} replace />} />
        {/* FE-SITEMAP-001: public Sitemap page. */}
        <Route path={SITEMAP_PATH} element={<SitemapPage />} />
        {/* FE-500-001: branded server-error page (the route error boundaries render the same page in place). */}
        <Route path={SERVER_ERROR_PATH} element={<ServerErrorPage variant="public" />} />
        {/* FE-MNT-001: branded maintenance page (MaintenanceGate never redirects away from it). */}
        <Route path={MAINTENANCE_PATH} element={<MaintenancePage />} />
        {PUBLIC_PLACEHOLDERS.map((p) => (
          <Route key={p.path} path={p.path} element={<PublicPlaceholderPage title={p.title} />} />
        ))}
        {/* FE-404-001: application-wide fallback. Inside PublicLayout for the shared header/footer; every declared route
            (public or protected) ranks above `*`, and the requested URL is kept (no redirect). */}
        <Route path="*" element={<NotFoundPage />} />
      </Route>
      <Route element={<ProtectedRoute />}>
        <Route element={<AppShell />}>
          <Route path={DASHBOARD_PATH} element={<DashboardPage />} />
          <Route path="/organizations/new" element={<CreateOrganizationPage />} />
          <Route path="/settings/members" element={<MembersPage />} />
          <Route path="/on-page-seo" element={<OnPageOverviewPage />} />
          <Route path="/on-page-seo/crawl-discovery" element={<CrawlDiscoveryPage />} />
          <Route path="/on-page-seo/crawl-history" element={<CrawlHistoryPage />} />
          <Route path="/on-page-seo/page-facts" element={<PageFactsPage />} />
          <Route path="/on-page-seo/page-facts/:crawlPageId" element={<PageFactsDetailPage />} />
          <Route path="/on-page-seo/technical-seo" element={<TechnicalSeoPage />} />
          <Route path="/on-page-seo/metadata-headings" element={<MetadataHeadingPage />} />
          <Route path="/on-page-seo/metadata-headings/issues/:issueId" element={<MetadataIssueDetailPage />} />
          <Route path="/on-page-seo/content-quality" element={<ContentQualityPage />} />
          <Route path="/on-page-seo/content-quality/issues/:issueId" element={<ContentQualityIssueDetailPage />} />
          <Route path="/on-page-seo/links-images" element={<LinksImagesPage />} />
          <Route path="/on-page-seo/links-images/issues/:issueId" element={<LinksImagesIssueDetailPage />} />
          <Route path="/on-page-seo/sitemaps" element={<SitemapsPage />} />
          <Route path="/on-page-seo/sitemaps/issues/:issueId" element={<SitemapIssueDetailPage />} />
          <Route path="/on-page-seo/sitemaps/:sitemapId" element={<SitemapDetailPage />} />
          <Route path="/on-page-seo/structured-data" element={<StructuredDataPage />} />
          <Route path="/on-page-seo/structured-data/issues/:issueId" element={<StructuredDataIssueDetailPage />} />
          <Route path="/on-page-seo/structured-data/entities/:entityId" element={<StructuredDataEntityDetailPage />} />
          <Route path="/on-page-seo/keyword-mapping" element={<KeywordMappingPage />} />
          <Route path="/on-page-seo/keyword-mapping/candidates/:candidateId" element={<KeywordMappingCandidateDetailPage />} />
          <Route path="/on-page-seo/recommendations" element={<RecommendationsPage />} />
          <Route path="/on-page-seo/recommendations/new" element={<RecommendationFormPage />} />
          <Route path="/on-page-seo/recommendations/:recommendationId/edit" element={<RecommendationFormPage />} />
          <Route path="/on-page-seo/recommendations/:recommendationId" element={<RecommendationDetailPage />} />
          <Route path="/on-page-seo/performance" element={<PerformancePage />} />
          <Route path="/on-page-seo/performance/pages/:pageId" element={<PerformanceDetailPage />} />
          <Route path="/on-page-seo/performance/pages/:pageId/recommendations" element={<PageRecommendationsPage />} />
          <Route path="/on-page-seo/performance/pages/:pageId/comparison" element={<PerformanceComparisonPage />} />
          <Route path="/on-page-seo/performance/pages/:pageId/improvement-history" element={<ImprovementHistoryPage />} />
          <Route path="/on-page-seo/performance/fix-plans" element={<FixPlansPage />} />
          <Route path="/on-page-seo/performance/fix-plans/:planId" element={<FixPlanDetailPage />} />
          <Route path="/on-page-seo/performance/fix-plans/:planId/history" element={<ImplementationHistoryPage />} />
          <Route path="/on-page-seo/performance/fix-plans/:planId/items/:itemId" element={<ImplementationGuidePage />} />
          {/* DG-ON-013: audit monitoring. Static segments (compare, comparisons) are declared before :snapshotId. */}
          <Route path="/on-page-seo/audit-monitoring" element={<AuditMonitoringPage />} />
          <Route path="/on-page-seo/audit-history" element={<AuditHistoryPage />} />
          <Route path="/on-page-seo/audit-history/compare" element={<CompareAuditsPage />} />
          <Route path="/on-page-seo/audit-history/comparisons/:comparisonId" element={<ComparisonDetailPage />} />
          <Route path="/on-page-seo/audit-history/:snapshotId" element={<AuditSnapshotPage />} />
          <Route path="/on-page-seo/issues/lifecycle" element={<IssueLifecyclePage />} />
          <Route path="/on-page-seo/issues/lifecycle/:issueId" element={<IssueLifecycleDetailPage />} />
          {/* DG-ON-013 Flow 2: static segments (new, edit, history, cleanup-*) are declared before :scheduleId. */}
          <Route path="/on-page-seo/audit-schedules" element={<AuditSchedulesPage />} />
          {/* GAP-09: the schedule form moved to the On-Page SEO Settings page; old links keep working. */}
          <Route path="/on-page-seo/audit-schedules/new" element={<ScheduleSettingsRedirect />} />
          <Route path="/on-page-seo/audit-schedules/:scheduleId/edit" element={<ScheduleSettingsRedirect />} />
          <Route path="/on-page-seo/audit-schedules/:scheduleId" element={<AuditScheduleDetailPage />} />
          <Route path="/on-page-seo/audit-notifications" element={<AuditNotificationsPage />} />
          <Route path="/on-page-seo/audit-notifications/history" element={<AuditNotificationHistoryPage />} />
          <Route path="/on-page-seo/audit-retention" element={<AuditRetentionPage />} />
          <Route path="/on-page-seo/audit-retention/cleanup-status" element={<CleanupStatusPage />} />
          <Route path="/on-page-seo/audit-retention/cleanup-history" element={<CleanupHistoryPage />} />
          {/* DG-ON-014: On-Page reports. The static segment (new) is declared before :reportId. */}
          <Route path="/on-page-seo/reports" element={<OnPageReportsPage />} />
          <Route path="/on-page-seo/reports/new" element={<CreateOnPageReportPage />} />
          <Route path="/on-page-seo/reports/exports" element={<OnPageExportsPage />} />
          <Route path="/on-page-seo/reports/:reportId" element={<OnPageReportPage />} />
          {/* DG-ON-015: CMS change application. Static segments are declared before the :param ones. */}
          <Route path="/on-page-seo/cms" element={<CmsOverviewPage />} />
          <Route path="/on-page-seo/cms/connect" element={<ConnectCmsPage />} />
          <Route path="/on-page-seo/cms/connections" element={<CmsConnectionsPage />} />
          <Route path="/on-page-seo/cms/connections/:connectionId" element={<CmsConnectionDetailPage />} />
          <Route path="/on-page-seo/cms/recommendations" element={<CmsRecommendationsPage />} />
          <Route path="/on-page-seo/cms/preview/:previewId" element={<CmsPreviewPage />} />
          <Route path="/on-page-seo/cms/changes/:changeId/approval" element={<CmsApprovalPage />} />
          <Route path="/on-page-seo/cms/changes/:changeId/progress" element={<CmsProgressPage />} />
          <Route path="/on-page-seo/cms/changes/:changeId/results" element={<CmsResultsPage />} />
          <Route path="/on-page-seo/cms/changes/:changeId/rollback" element={<CmsRollbackPage />} />
          <Route path="/on-page-seo/cms/audit-logs" element={<CmsAuditPage />} />
          {/* DG-ON-016: On-Page SEO Settings (final tab). */}
          <Route path="/on-page-seo/settings" element={<OnPageSettingsPage />} />
          <Route path="/websites" element={<WebsitesPage />} />
          {/* FE-ON-016: the paged Findings page replaces /seo; the previous page stays reachable at /seo/classic. */}
          <Route path="/seo" element={<SeoIssuesPage />} />
          <Route path="/seo/classic" element={<SeoPage />} />
          <Route path="/accessibility" element={<AccessibilityPage />} />
          <Route path="/websites/:websiteId/accessibility" element={<AccessibilityWebsitePage />} />
          <Route path="/websites/:websiteId/accessibility/issues/:findingId" element={<AccessibilityIssuePage />} />
          <Route path="/websites/:websiteId/accessibility/pages" element={<AccessibilityPagesPage />} />
          <Route path="/problems" element={<ProblemDashboardPage />} />
          <Route path="/problems/:source/:id" element={<ProblemDetailPage />} />
          <Route path="/problems/:source/:id/fix" element={<GuidedFixPage />} />
          <Route path="/fix-center" element={<FixCenterPage />} />
          <Route path="/fix-center/rules/:ruleCode" element={<FixGroupPage />} />
          <Route path="/websites/:websiteId/problems" element={<WebsiteProblemsRedirect />} />
          <Route path="/history" element={<MonitoringHistoryPage />} />
          <Route path="/reports" element={<ReportsPage />} />
          <Route path="/settings/notifications" element={<NotificationSettingsPage />} />
          <Route path="/billing" element={<BillingPage />} />
          <Route path="/settings/billing" element={<BillingPage />} />
          <Route path="/settings/profile" element={<PlaceholderPage title="Edit profile" ticket="DG-AUTH-003" />} />
          {/* UTH-001: Change Password (Screens 9-10) replaces the DG-AUTH-004 placeholder. */}
          <Route path="/settings/password" element={<ChangePasswordPage />} />
        </Route>
      </Route>
    </Routes>
    </MaintenanceGate>
  );
}

/** GAP-09: old schedule create/edit links open the On-Page SEO Settings page, keeping the selected website (`?websiteId=`). */
function ScheduleSettingsRedirect() {
  const { search } = useLocation();
  return <Navigate to={{ pathname: ONPAGE_SETTINGS_PATH, search }} replace />;
}
