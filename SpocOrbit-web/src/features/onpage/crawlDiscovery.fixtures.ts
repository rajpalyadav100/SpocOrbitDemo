// DG-ON-002: realistic fixtures in the real BE-ON-002 shapes, with the Figma values. Imported by tests only; never by production components.
import type { CrawlConfiguration, CrawlHistoryPage, CrawlJob, CrawlJobDetail } from '../../types/crawl';
import type { SeoOverview } from '../../types/seo';
import type { Website } from '../../types/website';

export const WID = '11111111-1111-4111-8111-111111111111';

export const website = (over: Partial<Website> = {}): Website => ({
  id: WID, name: 'demo.spocorbit.com', url: 'https://demo.spocorbit.com', status: 'Active',
  verificationStatus: 'Verified', renderMode: 'Http', createdAt: '2026-01-01T00:00:00Z', updatedAt: '2026-01-01T00:00:00Z', ...over,
});

export const runningJob: CrawlJob = {
  id: 'j1', websiteId: WID, status: 'Running', requestedAt: '2026-11-12T09:23:00Z',
  startedAt: '2026-11-12T09:24:00Z', completedAt: null, pagesCrawled: 2348, pagesDiscovered: 2864, error: null,
};

export const completedJob: CrawlJob = {
  id: 'j2', websiteId: WID, status: 'Completed', requestedAt: '2026-11-05T10:10:00Z',
  startedAt: '2026-11-05T10:11:00Z', completedAt: '2026-11-05T10:46:00Z', pagesCrawled: 2801, pagesDiscovered: 2817, error: null,
};

export const runningDetail: CrawlJobDetail = {
  jobId: 'j1', websiteId: WID, status: 'Running', requestedAt: runningJob.requestedAt, startedAt: runningJob.startedAt,
  completedAt: null, cancelledAt: null, progressPercent: 68, elapsedSeconds: 756, issuesFound: 1143,
  counts: { discovered: 2864, queued: 142, crawled: 2348, skipped: 176, failed: 58 },
  ruleSetVersion: 'v1.3.0', crawlSourceSummary: 'homepage,sitemap,seed', error: null,
};

export const completedDetail: CrawlJobDetail = {
  ...runningDetail, jobId: 'j2', status: 'Completed', completedAt: completedJob.completedAt, progressPercent: 100,
  counts: { discovered: 2817, queued: 0, crawled: 2801, skipped: 10, failed: 6 },
};

export const config: CrawlConfiguration = {
  websiteId: WID, configurationId: 'c1', name: 'Default',
  limits: { maxPages: 5000, maxDepth: 5, timeLimitSeconds: 3600, maxPageSizeBytes: 10 * 1024 * 1024, maxConcurrency: 10, requestsPerHostSecond: 2 },
  serverMaximums: { maxPages: 10000, maxDepth: 10, timeLimitSeconds: 7200, maxPageSizeBytes: 20 * 1024 * 1024, maxConcurrency: 20, requestsPerHostSecond: 5 },
  sources: { homepage: true, sitemap: true, seedUrls: true },
  seedUrls: ['https://demo.spocorbit.com/products', 'https://demo.spocorbit.com/services', 'https://demo.spocorbit.com/blog'],
  allowedDomains: ['demo.spocorbit.com'],
  policy: { respectRobotsTxt: true, blockPrivateNetworks: true, preventSsrf: true, followRedirects: true },
  ruleSetVersion: 'v1.3.0',
};

export const history: CrawlHistoryPage = {
  page: 1, pageSize: 5, totalCount: 3, totalPages: 1, hasNext: false, hasPrevious: false,
  items: [
    { jobId: 'a1b2c3d4-0000-4000-8000-000000000001', requestedAt: '2026-11-12T09:23:00Z', startedAt: '2026-11-12T09:24:00Z', completedAt: null, pagesDiscovered: 2864, pagesCrawled: 2348, issuesFound: 1143, status: 'Running' },
    { jobId: 'f9e8d7c6-0000-4000-8000-000000000002', requestedAt: '2026-11-05T10:10:00Z', startedAt: '2026-11-05T10:11:00Z', completedAt: '2026-11-05T10:46:00Z', pagesDiscovered: 2817, pagesCrawled: 2801, issuesFound: 1096, status: 'Completed', auditCode: 'AUD-20261105-001' },
    { jobId: '12345678-0000-4000-8000-000000000003', requestedAt: '2026-10-29T09:36:00Z', startedAt: '2026-10-29T09:37:00Z', completedAt: '2026-10-29T10:08:00Z', pagesDiscovered: 2728, pagesCrawled: 2701, issuesFound: 1062, status: 'Completed' },
  ],
};

export const overview: SeoOverview = {
  website: { id: WID, name: 'demo.spocorbit.com', url: 'https://demo.spocorbit.com', verificationStatus: 'Verified' },
  latestCrawl: completedJob,
  summary: { pagesCrawled: 2801, errors: 286, warnings: 379, info: 478, totalIssues: 1143 },
  topIssues: [], topAffectedPages: [], recentIssues: [],
};
