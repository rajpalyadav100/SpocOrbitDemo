import { matchPath } from 'react-router-dom';
import { brand } from '../brand/brand';

/** Ordered most-specific first; the first matching pattern wins. FE-REN-001. */
const ROUTE_TITLES: ReadonlyArray<readonly [pattern: string, title: string]> = [
  ['/login', 'Sign in'],
  ['/register', 'Create account'],
  ['/forgot-password', 'Forgot password'],
  ['/reset-password', 'Set a new password'], // FE-AUTH-RP-001
  ['/verify-email/sent', 'Check your email'],
  ['/verify-email/resend', 'Resend verification email'],
  ['/verify-email', 'Verify your email'], // AUTH-002
  ['/email-verified', 'Email verified'], // AUTH-002
  ['/organizations/new', 'New organization'],
  ['/settings/members', 'Members'],
  ['/settings/notifications', 'Notification settings'],
  ['/settings/billing', 'Billing'],
  ['/settings/profile', 'Edit profile'],
  ['/settings/password', 'Change password'],
  ['/on-page-seo/crawl-discovery', 'Crawl & Discovery'],
  ['/on-page-seo/crawl-history', 'Crawl History'],
  ['/on-page-seo/page-facts/:crawlPageId', 'Page facts detail'],
  ['/on-page-seo/page-facts', 'Page Facts'],
  ['/on-page-seo/technical-seo', 'Technical SEO & Indexability'],
  ['/on-page-seo/metadata-headings/issues/:issueId', 'Action Detail'],
  ['/on-page-seo/metadata-headings', 'Metadata & Heading Analysis'],
  ['/on-page-seo/content-quality/issues/:issueId', 'Action Detail'],
  ['/on-page-seo/content-quality', 'Content Quality & Page Relevance'],
  ['/on-page-seo/links-images/issues/:issueId', 'Action Detail'],
  ['/on-page-seo/links-images', 'Links & Images'],
  ['/on-page-seo/sitemaps/issues/:issueId', 'Sitemap Issue Detail'],
  ['/on-page-seo/sitemaps/:sitemapId', 'Sitemap Detail'],
  ['/on-page-seo/sitemaps', 'Sitemap & Indexability Validation'],
  ['/on-page-seo/structured-data/issues/:issueId', 'Structured Data Issue Detail'],
  ['/on-page-seo/structured-data/entities/:entityId', 'Schema Entity Detail'],
  ['/on-page-seo/structured-data', 'Structured Data'],
  ['/on-page-seo/keyword-mapping/candidates/:candidateId', 'Cannibalization Candidate Detail'],
  ['/on-page-seo/keyword-mapping', 'Keyword Mapping & Cannibalization'],
  ['/on-page-seo/recommendations/new', 'Create Recommendation'],
  ['/on-page-seo/recommendations/:recommendationId/edit', 'Edit Recommendation'],
  ['/on-page-seo/recommendations/:recommendationId', 'Recommendation Detail'],
  ['/on-page-seo/recommendations', 'Page Optimization Recommendations'],
  ['/on-page-seo/performance/fix-plans/:planId/items/:itemId', 'Implementation Guide'],
  ['/on-page-seo/performance/fix-plans/:planId/history', 'Implementation History'],
  ['/on-page-seo/performance/fix-plans/:planId', 'Fix Plan Detail'],
  ['/on-page-seo/performance/fix-plans', 'Fix Plans'],
  ['/on-page-seo/performance/pages/:pageId/recommendations', 'Improvement Recommendations'],
  ['/on-page-seo/performance/pages/:pageId/comparison', 'Performance Comparison'],
  ['/on-page-seo/performance/pages/:pageId/improvement-history', 'Improvement History'],
  ['/on-page-seo/performance/pages/:pageId', 'Page Performance Detail'],
  ['/on-page-seo/performance', 'Page Performance & Core Web Vitals'],
  ['/on-page-seo/audit-monitoring', 'Audit Monitoring'],
  ['/on-page-seo/audit-history/compare', 'Compare Audits'],
  ['/on-page-seo/audit-history/comparisons/:comparisonId', 'Audit Comparison'],
  ['/on-page-seo/audit-history/:snapshotId', 'Audit Snapshot'],
  ['/on-page-seo/audit-history', 'Audit History'],
  ['/on-page-seo/issues/lifecycle/:issueId', 'Issue Lifecycle Detail'],
  ['/on-page-seo/issues/lifecycle', 'Issue Lifecycle'],
  ['/on-page-seo/audit-schedules/:scheduleId', 'Audit Schedule Detail'],
  ['/on-page-seo/audit-schedules', 'Audit Schedules'],
  ['/on-page-seo/audit-notifications/history', 'Notification History'],
  ['/on-page-seo/audit-notifications', 'Audit Notifications'],
  ['/on-page-seo/audit-retention/cleanup-status', 'Cleanup Status'],
  ['/on-page-seo/audit-retention/cleanup-history', 'Cleanup History'],
  ['/on-page-seo/audit-retention', 'Audit Retention'],
  ['/on-page-seo/cms/connections/:connectionId', 'CMS Connection Details'],
  ['/on-page-seo/cms/connections', 'CMS Connections'],
  ['/on-page-seo/cms/connect', 'Connect CMS'],
  ['/on-page-seo/cms/recommendations', 'CMS Recommendations'],
  ['/on-page-seo/cms/preview/:previewId', 'Preview CMS Changes'],
  ['/on-page-seo/cms/changes/:changeId/approval', 'Approve CMS Changes'],
  ['/on-page-seo/cms/changes/:changeId/progress', 'CMS Publishing Progress'],
  ['/on-page-seo/cms/changes/:changeId/results', 'CMS Publishing Results'],
  ['/on-page-seo/cms/changes/:changeId/rollback', 'CMS Rollback'],
  ['/on-page-seo/cms/audit-logs', 'CMS Audit History'],
  ['/on-page-seo/cms', 'CMS Integration'],
  ['/on-page-seo/reports/new', 'Create On-Page Report'],
  ['/on-page-seo/reports/exports', 'Export Queue & History'],
  ['/on-page-seo/reports/:reportId', 'On-Page Report'],
  ['/on-page-seo/reports', 'On-Page Reports'],
  ['/on-page-seo/settings', 'On-Page SEO Settings'],
  ['/on-page-seo', 'On-Page SEO'],
  ['/websites/:websiteId/accessibility/issues/:findingId', 'Accessibility issue'],
  ['/websites/:websiteId/accessibility/pages', 'Scanned pages'],
  ['/websites/:websiteId/accessibility', 'Accessibility'],
  ['/websites/:websiteId/problems', 'Problems'],
  ['/websites', 'Websites'],
  ['/problems/:source/:id/fix', 'Guided fix'],
  ['/problems/:source/:id', 'Problem detail'],
  ['/problems', 'Problems'],
  ['/fix-center/rules/:ruleCode', 'Fix Center'],
  ['/fix-center', 'Fix Center'],
  ['/accessibility', 'Accessibility'],
  ['/seo/classic', 'SEO issues (classic)'],
  ['/seo', 'SEO Issues – Findings'],
  ['/history', 'Monitoring history'],
  ['/reports', 'Reports'],
  ['/billing', 'Billing'],
  ['/dashboard', 'Dashboard'],
  // FE-HOME-001: public marketing routes.
  ['/about', 'About Us'],
  ['/contact', 'Contact Us'],
  ['/resources', 'Resources'],
  ['/blog/:slug', 'Blog'], // FE-BLOG-001: article pages
  ['/blog', 'Blog'],
  ['/case-studies/:slug', 'Case Studies'], // FE-CASE-001: detail pages
  ['/case-studies', 'Case Studies'],
  ['/help/articles/:slug', 'Help Center'], // FE-HELP-001: article pages
  ['/help', 'Help Center'],
  ['/faqs', 'FAQs'],
  ['/security', 'Security & Trust'],
  ['/privacy-policy', 'Privacy Policy'], // FE-LEGAL-001 (/privacy redirects here)
  ['/terms', 'Terms & Conditions'],
  ['/cookie-policy', 'Cookie Policy'], // FE-LEGAL-003 (/cookies redirects here)
  ['/refund-policy', 'Refund Policy'], // FE-LEGAL-004 (/refund redirects here)
  ['/sitemap', 'Sitemap'], // FE-SITEMAP-001
  ['/server-error', 'Server Error'], // FE-500-001
  ['/maintenance', 'Under Maintenance'], // FE-MNT-001
  // FE-MKT-004: public Platform Features page.
  ['/features', 'Platform Features'],
  // FE-MKT-001: public feature pages.
  ['/features/on-page-seo', 'On-Page SEO Features'],
  // FE-MKT-002
  ['/features/off-page-seo', 'Off-Page SEO Features'],
  // FE-MKT-003
  ['/features/ai-growth-manager', 'AI Growth Manager Features'],
  // FE-MKT-005
  ['/features/seo-reporting', 'SEO Reporting Features'],
  // FE-INT-001
  ['/integrations', 'Integrations'],
  // FE-PRICE-001
  ['/pricing', 'Pricing & Plans'],
  ['/', 'SEO Growth Platform'],
];

/** "{Page} · SpocOrbit" for a pathname; unknown paths read as "Page not found". */
export function titleForPath(pathname: string): string {
  const hit = ROUTE_TITLES.find(([pattern]) => matchPath({ path: pattern, end: true }, pathname));
  return `${hit ? hit[1] : 'Page not found'} · ${brand.productName}`;
}
