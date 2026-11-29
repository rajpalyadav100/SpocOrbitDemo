import type { CrawlSettings } from '../../../types/crawlSettings';

// DG-ON-016-FE: test fixtures matching the draft contract (DG-ON-016-FE-NOTES.md).

export const WID = '11111111-1111-4111-8111-111111111111';

const mod = (code: string, label: string, selected: boolean, over: Partial<CrawlSettings['modules'][number]> = {}) => ({
  code, label, description: `${label} checks.`, executable: true, available: true, unavailableReason: null, selected, ...over,
});

// DG-ON-017-FE: email report block (draft contract, DG-ON-017-FE-NOTES.md).
export const emailReport = (over: Partial<NonNullable<CrawlSettings['emailReport']>> = {}): NonNullable<CrawlSettings['emailReport']> => ({
  supportedEvents: ['ScheduledCompleted', 'ManualCompleted', 'PartiallyCompleted', 'Failed'],
  emailAvailable: true,
  unavailableReason: null,
  events: { scheduledCompleted: true, manualCompleted: false, partiallyCompleted: false, failed: true, pageLimitReached: false },
  recipientsVisible: true,
  canManageRecipients: true,
  maxRecipients: 10,
  recipients: [{ email: 'owner@spocorbit.com', name: 'Olivia Owner' }],
  ...over,
});

export const settings = (over: Partial<CrawlSettings> = {}): CrawlSettings => ({
  websiteId: WID,
  isDefault: false,
  version: 'v1',
  schedule: {
    enabled: true, frequency: 'Weekly', dayOfWeek: 'Monday', timeOfDay: '02:00', timezone: 'Website',
    nextRunAt: '2026-11-23T02:00:00', supportedFrequencies: ['Daily', 'Weekly'], supportedTimezones: ['Website', 'UTC'],
  },
  modules: [
    mod('TechnicalSeo', 'Technical SEO & Indexability', true),
    mod('MetadataHeadings', 'Metadata & Headings', true),
    mod('KeywordMapping', 'Keyword Mapping', false, { available: false, unavailableReason: 'Upgrade your plan to run Keyword Mapping automatically.' }),
    mod('AuditMonitoring', 'Audit Monitoring', false, { executable: false }),
  ],
  scope: {
    source: 'WebsiteUrl',
    sources: [
      { code: 'WebsiteUrl', available: true, reason: null },
      { code: 'Sitemap', available: true, reason: null },
      { code: 'DiscoveredUrls', available: true, reason: null },
    ],
    websiteUrl: 'https://www.spocorbit.com', sitemapUrl: null, discoveredUrlCount: 0,
    maxPages: 25, planMaxPages: 25, planName: 'Free', maxDepth: 3, maxDepthLimit: 5,
    includePatterns: [], excludePatterns: [], respectRobotsTxt: true,
  },
  execution: { skipUnchanged: true, avoidOverlap: true, retryFailedPages: true, stopAtPlanLimit: true },
  notifications: { supported: ['CrawlCompleted', 'CrawlFailed'], crawlCompleted: true, crawlFailed: true, planLimitReached: false },
  emailReport: emailReport(),
  ...over,
});
