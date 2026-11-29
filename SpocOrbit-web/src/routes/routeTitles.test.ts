import { describe, expect, it } from 'vitest';
import { titleForPath } from './routeTitles';

describe('titleForPath', () => {
  it.each([
    ['/verify-email', 'Verify your email · SpocOrbit'],
    ['/verify-email/sent', 'Check your email · SpocOrbit'],
    ['/verify-email/resend', 'Resend verification email · SpocOrbit'],
    ['/email-verified', 'Email verified · SpocOrbit'], // AUTH-002
    ['/on-page-seo', 'On-Page SEO · SpocOrbit'],
    ['/features', 'Platform Features · SpocOrbit'], // FE-MKT-004
    ['/sitemap', 'Sitemap · SpocOrbit'], // FE-SITEMAP-001
    ['/server-error', 'Server Error · SpocOrbit'], // FE-500-001
    ['/maintenance', 'Under Maintenance · SpocOrbit'], // FE-MNT-001
    ['/features/on-page-seo', 'On-Page SEO Features · SpocOrbit'],
    ['/features/ai-growth-manager', 'AI Growth Manager Features · SpocOrbit'],
    ['/on-page-seo/crawl-discovery', 'Crawl & Discovery · SpocOrbit'],
    ['/on-page-seo/crawl-history', 'Crawl History · SpocOrbit'],
    ['/on-page-seo/page-facts', 'Page Facts · SpocOrbit'],
    ['/on-page-seo/technical-seo', 'Technical SEO & Indexability · SpocOrbit'],
    ['/on-page-seo/page-facts/abc', 'Page facts detail · SpocOrbit'],
    ['/on-page-seo/metadata-headings', 'Metadata & Heading Analysis · SpocOrbit'],
    ['/on-page-seo/metadata-headings/issues/abc', 'Action Detail · SpocOrbit'],
    ['/on-page-seo/content-quality', 'Content Quality & Page Relevance · SpocOrbit'],
    ['/on-page-seo/content-quality/issues/abc', 'Action Detail · SpocOrbit'],
    ['/on-page-seo/links-images', 'Links & Images · SpocOrbit'],
    ['/on-page-seo/links-images/issues/abc', 'Action Detail · SpocOrbit'],
    ['/on-page-seo/sitemaps', 'Sitemap & Indexability Validation · SpocOrbit'],
    ['/on-page-seo/sitemaps/abc', 'Sitemap Detail · SpocOrbit'],
    ['/on-page-seo/sitemaps/issues/abc', 'Sitemap Issue Detail · SpocOrbit'],
    ['/on-page-seo/structured-data', 'Structured Data · SpocOrbit'],
    ['/on-page-seo/structured-data/issues/abc', 'Structured Data Issue Detail · SpocOrbit'],
    ['/on-page-seo/structured-data/entities/abc', 'Schema Entity Detail · SpocOrbit'],
    ['/on-page-seo/performance', 'Page Performance & Core Web Vitals · SpocOrbit'],
    ['/on-page-seo/performance/pages/abc', 'Page Performance Detail · SpocOrbit'],
    ['/on-page-seo/performance/pages/abc/recommendations', 'Improvement Recommendations · SpocOrbit'],
    ['/on-page-seo/performance/pages/abc/comparison', 'Performance Comparison · SpocOrbit'],
    ['/on-page-seo/performance/pages/abc/improvement-history', 'Improvement History · SpocOrbit'],
    ['/on-page-seo/performance/fix-plans', 'Fix Plans · SpocOrbit'],
    ['/on-page-seo/performance/fix-plans/p1', 'Fix Plan Detail · SpocOrbit'],
    ['/on-page-seo/performance/fix-plans/p1/history', 'Implementation History · SpocOrbit'],
    ['/on-page-seo/performance/fix-plans/p1/items/i1', 'Implementation Guide · SpocOrbit'],
    ['/on-page-seo/cms', 'CMS Integration · SpocOrbit'],
    ['/on-page-seo/cms/connections/c1', 'CMS Connection Details · SpocOrbit'],
    ['/on-page-seo/cms/changes/c1/approval', 'Approve CMS Changes · SpocOrbit'],
    ['/problems', 'Problems · SpocOrbit'],
    ['/problems/seo/12','Problem detail · SpocOrbit'],
    ['/problems/seo/12/fix', 'Guided fix · SpocOrbit'],
    ['/fix-center', 'Fix Center · SpocOrbit'],
    ['/websites/3/accessibility/pages', 'Scanned pages · SpocOrbit'],
    ['/dashboard', 'Dashboard · SpocOrbit'],
    ['/', 'SEO Growth Platform · SpocOrbit'],
    ['/privacy-policy', 'Privacy Policy · SpocOrbit'],
    ['/cookie-policy', 'Cookie Policy · SpocOrbit'],
    ['/contact', 'Contact Us · SpocOrbit'],
    ['/nope', 'Page not found · SpocOrbit'],
  ])('%s -> %s', (path, expected) => {
    expect(titleForPath(path)).toBe(expected);
  });
});
