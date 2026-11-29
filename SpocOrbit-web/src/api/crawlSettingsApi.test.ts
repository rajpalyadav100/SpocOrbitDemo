import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), put: vi.fn() } }));
vi.mock('./crawlApi', () => ({ getCrawlStatus: vi.fn() }));
import { api } from './client';
import { getCrawlStatus } from './crawlApi';
import { getCrawlSettings, updateCrawlSettings, type BackendCrawlSettings } from './crawlSettingsApi';
import type { UpdateCrawlSettingsRequest } from '../types/crawlSettings';

// DG-ON-017: the page's draft types are adapted to the real backend contract (GET/PUT /v1/websites/{id}/crawl-settings).

const backend: BackendCrawlSettings = {
  websiteId: 'w1',
  hasSavedSettings: false,
  schedule: { enabled: true, frequency: 'Weekly', dayOfWeek: 1, timeOfDay: '02:00', timezone: 'UTC', nextRunAt: '2026-11-23T02:00:00Z', lastRunAt: null, lastRunStatus: null },
  modules: [
    { code: 'Metadata', name: 'Metadata & Headings', description: 'd', order: 2, selectable: true, selected: true, alwaysOn: false, available: true,
      entitled: true, requiresPageFacts: true, dependsOn: [], featureCode: null, defaultEnabled: true, reason: null },
    { code: 'AuditMonitoring', name: 'Audit Monitoring', description: 'd', order: 10, selectable: false, selected: true, alwaysOn: true, available: false,
      entitled: true, requiresPageFacts: false, dependsOn: [], featureCode: null, defaultEnabled: true, reason: 'Runs automatically.' },
  ],
  scope: { sourceMode: 'XmlSitemap', websiteUrl: 'https://s.com', sitemapUrl: 'https://s.com/sitemap.xml', maxPages: 20, maxDepth: 3,
    includePatterns: ['/blog/*'], excludePatterns: [], respectRobotsTxt: true },
  execution: { skipUnchangedPages: false, avoidOverlappingJobs: true, retryFailedPages: true, maxRetries: 2, stopAtPlanLimit: true },
  limits: { planPageLimit: 25, serverMaxPages: 5000, serverMaxDepth: 10, serverMaxRetries: 3, maxUrlPatterns: 20, dailyAllowed: false },
  notifications: { crawlCompleted: true, crawlFailed: true, limitReached: false },
};

describe('crawlSettingsApi (DG-ON-017)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.put).mockReset();
    vi.mocked(getCrawlStatus).mockResolvedValue({ websiteId: 'w1', latestJob: null, lastCrawlAt: null, schedule: null });
  });

  it('loads the backend settings and maps them to the page model', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { success: true, payload: backend } });

    const s = await getCrawlSettings('w1');

    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/crawl-settings');
    expect(s.isDefault).toBe(true);
    expect(s.schedule.dayOfWeek).toBe('Monday');
    expect(s.schedule.supportedFrequencies).toEqual(['Weekly', 'Monthly']); // GAP-30: Monthly needs no plan feature
    expect(s.scope.source).toBe('Sitemap');
    expect(s.scope.planMaxPages).toBe(25);
    expect(s.modules.filter((m) => m.executable).map((m) => m.code)).toEqual(['Metadata']);
    expect(s.notifications?.planLimitReached).toBe(false);
    expect(s.emailReport).toBeNull();
  });

  it('DG-ON-017-FE: passes the draft email report block through when the backend returns it', async () => {
    const emailReport = {
      supportedEvents: ['ScheduledCompleted' as const], emailAvailable: true, unavailableReason: null,
      events: { scheduledCompleted: true, manualCompleted: false, partiallyCompleted: false, failed: false, pageLimitReached: false },
      recipientsVisible: true, canManageRecipients: true, maxRecipients: 10, recipients: [{ email: 'a@s.com', name: null }],
    };
    vi.mocked(api.get).mockResolvedValue({ data: { success: true, payload: { ...backend, emailReport } } });
    expect((await getCrawlSettings('w1')).emailReport).toEqual(emailReport);

    vi.mocked(api.put).mockResolvedValue({ data: { success: true, payload: backend } });
    const request: UpdateCrawlSettingsRequest = {
      schedule: { enabled: true, frequency: 'Weekly', dayOfWeek: 'Monday', timeOfDay: '02:00', timezone: 'UTC' },
      modules: ['Metadata'],
      scope: { source: 'WebsiteUrl', sitemapUrl: null, maxPages: 20, maxDepth: 3, includePatterns: [], excludePatterns: [] },
      execution: { skipUnchanged: true, avoidOverlap: true, retryFailedPages: true, stopAtPlanLimit: true },
      notifications: null,
      emailReport: { events: emailReport.events, recipients: ['a@s.com'] },
    };
    await updateCrawlSettings('w1', '', request);
    expect(vi.mocked(api.put).mock.calls[0][1]).toMatchObject({ emailReport: { events: emailReport.events, recipients: ['a@s.com'] } });
  });

  it('GAP-30: sends the day of month for a monthly schedule', async () => {
    vi.mocked(api.put).mockResolvedValue({ data: { success: true, payload: backend } });
    const request: UpdateCrawlSettingsRequest = {
      schedule: { enabled: true, frequency: 'Monthly', dayOfWeek: null, dayOfMonth: 15, timeOfDay: '02:00', timezone: 'UTC' },
      modules: ['Metadata'],
      scope: { source: 'WebsiteUrl', sitemapUrl: null, maxPages: 20, maxDepth: 3, includePatterns: [], excludePatterns: [] },
      execution: { skipUnchanged: true, avoidOverlap: true, retryFailedPages: true, stopAtPlanLimit: true },
      notifications: null,
      emailReport: null,
    };

    await updateCrawlSettings('w1', '', request);

    expect(vi.mocked(api.put).mock.calls[0][1]).toMatchObject({
      schedule: { enabled: true, frequency: 'Monthly', dayOfWeek: null, dayOfMonth: 15, timeOfDay: '02:00', timezone: 'UTC' },
    });
  });

  it('saves in the backend shape and returns the normalized settings', async () => {
    vi.mocked(api.put).mockResolvedValue({ data: { success: true, payload: backend } });
    const request: UpdateCrawlSettingsRequest = {
      schedule: { enabled: true, frequency: 'Weekly', dayOfWeek: 'Monday', timeOfDay: '02:00', timezone: 'Website' },
      modules: ['Metadata'],
      scope: { source: 'DiscoveredUrls', sitemapUrl: null, maxPages: 20, maxDepth: 3, includePatterns: [], excludePatterns: [] },
      execution: { skipUnchanged: true, avoidOverlap: true, retryFailedPages: true, stopAtPlanLimit: true, retryMaxAttempts: 2 },
      notifications: { crawlCompleted: true, crawlFailed: false, planLimitReached: true },
      emailReport: null,
    };

    const s = await updateCrawlSettings('w1', '', request);

    expect(api.put).toHaveBeenCalledWith('/v1/websites/w1/crawl-settings', {
      schedule: { enabled: true, frequency: 'Weekly', dayOfWeek: 1, timeOfDay: '02:00', timezone: null },
      modules: ['Metadata'],
      scope: { sourceMode: 'ExistingUrls', sitemapUrl: '', maxPages: 20, maxDepth: 3, includePatterns: [], excludePatterns: [] },
      execution: { skipUnchangedPages: true, retryFailedPages: true, maxRetries: 2 },
      notifications: { crawlCompleted: true, crawlFailed: false, limitReached: true },
    });
    expect(s.websiteId).toBe('w1');
  });
});
