// FE-ON-008: fixtures in the real BE-ON-008 shapes (SitemapModels.cs). Imported by tests only.
import type { SmComparison, SmIssue, SmIssueDetail, SmSitemap, SmSitemapDetail, SmSummary, SmUrl } from '../../../types/sitemap';
import { AUDIT } from '../pageFacts/pageFacts.fixtures';

export { paged } from '../metadata/metadata.fixtures';

export const SITEMAP = '66666666-6666-4666-8666-666666666666';
export const INDEX = '88888888-8888-4888-8888-888888888888';
export const ISSUE = '77777777-7777-4777-8777-777777777777';

export const summary = (over: Partial<SmSummary> = {}): SmSummary => ({
  websiteId: '11111111-1111-4111-8111-111111111111', auditId: AUDIT, processingStatus: 'Completed', lastProcessedAt: '2026-11-12T09:24:00Z', ruleSetVersion: '1.0.0',
  sitemapCount: 3, sitemapIndexCount: 1, sitemapFileCount: 2, totalSitemapUrls: 12468, validUrls: 11962, warningUrls: 299, errorUrls: 107,
  matchedCrawlCount: 10284, sitemapOnlyCount: 2184, crawlOnlyCount: 126, comparisonState: 'Available', issueCount: 406, failedRules: [],
  ...over,
});

export const comparison = (over: Partial<SmComparison> = {}): SmComparison => ({
  websiteId: '11111111-1111-4111-8111-111111111111', auditId: AUDIT, state: 'Available', processedAt: '2026-11-12T09:24:00Z', totalSitemapUrls: 12468, validUrls: 11962,
  warningUrls: 299, errorUrls: 107, matchedWithCrawl: 10284, sitemapOnly: 2184, crawlOnly: 126, canonicalConflicts: 87, noindexUrls: 12,
  ...over,
});

export const sitemap = (over: Partial<SmSitemap> = {}): SmSitemap => ({
  id: SITEMAP, sitemapUrl: 'https://demo.spocorbit.com/sitemap-pages.xml', sitemapType: 'Sitemap', parentSitemapId: INDEX, parentSitemapUrl: 'https://demo.spocorbit.com/sitemap.xml',
  urlCount: 9842, validationStatus: 'Valid', lastModified: '2026-11-11T18:40:00Z', fileSizeBytes: 1258291, discoverySource: 'SitemapIndex',
  ...over,
});

export const indexFile = (over: Partial<SmSitemap> = {}): SmSitemap => sitemap({
  id: INDEX, sitemapUrl: 'https://demo.spocorbit.com/sitemap.xml', sitemapType: 'SitemapIndex', parentSitemapId: null, parentSitemapUrl: null, urlCount: 0,
  discoverySource: 'RobotsTxt', ...over,
});

export const urlRow = (over: Partial<SmUrl> = {}): SmUrl => ({
  id: 'u1', sitemapId: SITEMAP, url: 'https://demo.spocorbit.com/products/', validationStatus: 'Valid', indexabilityStatus: 'Indexable', canonicalUrl: 'https://demo.spocorbit.com/products/',
  canonicalMatchStatus: 'Match', crawlStatusCode: 200, isFoundInCrawl: true, lastCrawledAt: '2026-11-12T09:21:00Z', issueCount: 0,
  ...over,
});

export const issue = (over: Partial<SmIssue> = {}): SmIssue => ({
  id: ISSUE, ruleCode: 'SM-001', ruleName: 'Invalid Sitemap XML', severity: 'Error', ruleVersion: '1.0.0', affectedUrls: 37,
  sampleEvidence: '/sitemap-blog.xml (XML parse error)', recommendation: 'Fix the XML syntax error in the sitemap file.',
  firstDetectedAt: '2026-11-12T09:24:00Z', lastDetectedAt: '2026-11-12T09:24:00Z', status: 'Open',
  ...over,
});

export const issueDetail = (over: Partial<SmIssueDetail> = {}): SmIssueDetail => ({
  issue: issue(), auditId: AUDIT, description: 'The sitemap could not be parsed as valid sitemap XML.', sitemapUrl: 'https://demo.spocorbit.com/sitemap-blog.xml',
  evidence: 'XML parse error: mismatched tag at line 12', recommendation: 'Fix the XML syntax error in the sitemap file.', totalAffected: 37, auditedAt: '2026-11-12T09:24:00Z',
  affectedUrls: [{ url: 'https://demo.spocorbit.com/old-page', sitemapUrl: 'https://demo.spocorbit.com/sitemap-blog.xml', evidence: 'Malformed entry' },
    { url: 'https://demo.spocorbit.com/temp/page', sitemapUrl: 'https://demo.spocorbit.com/sitemap-blog.xml', evidence: 'Invalid tag' }],
  ...over,
});

export const sitemapDetail = (over: Partial<SmSitemapDetail> = {}): SmSitemapDetail => ({
  id: SITEMAP, websiteId: '11111111-1111-4111-8111-111111111111', auditId: AUDIT, sitemapUrl: 'https://demo.spocorbit.com/sitemap-pages.xml', sitemapType: 'Sitemap',
  parentSitemapId: INDEX, parentSitemapUrl: 'https://demo.spocorbit.com/sitemap.xml', validationStatus: 'Valid', processingStatus: 'Completed', httpStatusCode: 200,
  contentType: 'application/xml', fileSizeBytes: 1258291, lastModified: '2026-11-11T18:40:00Z', discoverySource: 'RobotsTxt', discoveredAt: '2026-11-12T09:20:00Z',
  processedAt: '2026-11-12T09:24:00Z', totalUrls: 9842, validUrls: 9712, warningCount: 99, errorCount: 31,
  ...over,
});
