import { api } from './client';
import { getCrawlStatus } from './crawlApi';
import type { ApiResponse } from '../types';
import type {
  CrawlReportEvents,
  CrawlSettings,
  CrawlSettingsEmailReport,
  CrawlSource,
  SettingsDayOfWeek,
  SettingsFrequency,
  UpdateCrawlSettingsRequest,
} from '../types/crawlSettings';
import { WEBSITE_TIMEZONE } from '../types/crawlSettings';

// DG-ON-017: On-Page SEO Settings. The page (DG-ON-016-FE) was built on a draft contract; this file adapts the real backend contract
// (GET/PUT /v1/websites/{id}/crawl-settings, see DG-ON-017-NOTES.md in the backend) to the page's CrawlSettings types, so the page
// components are unchanged. Run Crawl Now keeps using crawlApi.startCrawl (the same job pipeline).

// ---- backend contract (hand-copied from Application/Models/Crawl/OnPageSettingsModels.cs) ----

interface BackendModule {
  code: string;
  name: string;
  description: string;
  order: number;
  selectable: boolean;
  selected: boolean;
  alwaysOn: boolean;
  available: boolean;
  entitled: boolean;
  requiresPageFacts: boolean;
  dependsOn: string[];
  featureCode: string | null;
  defaultEnabled: boolean;
  reason: string | null;
}

export interface BackendCrawlSettings {
  websiteId: string;
  hasSavedSettings: boolean;
  schedule: {
    enabled: boolean;
    frequency: 'Daily' | 'Weekly' | 'Monthly';
    /** 0 = Sunday ... 6 = Saturday. */
    dayOfWeek: number | null;
    /** GAP-30: 1 .. 28 for Monthly, otherwise null. */
    dayOfMonth?: number | null;
    timeOfDay: string;
    timezone: string;
    nextRunAt: string | null;
    lastRunAt: string | null;
    lastRunStatus: string | null;
  };
  modules: BackendModule[];
  scope: {
    sourceMode: 'WebsiteUrl' | 'XmlSitemap' | 'ExistingUrls';
    websiteUrl: string;
    sitemapUrl: string | null;
    maxPages: number;
    maxDepth: number;
    includePatterns: string[];
    excludePatterns: string[];
    respectRobotsTxt: boolean;
  };
  execution: {
    skipUnchangedPages: boolean;
    avoidOverlappingJobs: boolean;
    retryFailedPages: boolean;
    maxRetries: number;
    stopAtPlanLimit: boolean;
  };
  limits: {
    planPageLimit: number | null;
    serverMaxPages: number;
    serverMaxDepth: number;
    serverMaxRetries: number;
    maxUrlPatterns: number;
    dailyAllowed: boolean;
  };
  notifications: { crawlCompleted: boolean; crawlFailed: boolean; limitReached: boolean };
  /** DG-ON-017-FE: DRAFT (DG-ON-017-BE not implemented, see DG-ON-017-FE-NOTES.md). Absent/null = email reports not offered. */
  emailReport?: CrawlSettingsEmailReport | null;
}

export interface BackendSaveCrawlSettingsRequest {
  schedule: { enabled: boolean; frequency: string; dayOfWeek: number | null; dayOfMonth?: number | null; timeOfDay: string; timezone: string | null };
  modules: string[];
  scope: {
    sourceMode: string;
    /** '' clears a saved sitemap URL. */
    sitemapUrl: string;
    maxPages: number;
    maxDepth: number;
    includePatterns: string[];
    excludePatterns: string[];
  };
  execution: { skipUnchangedPages: boolean; retryFailedPages: boolean; maxRetries: number | null };
  notifications: { crawlCompleted: boolean; crawlFailed: boolean; limitReached: boolean } | null;
  /** DG-ON-017-FE: DRAFT; sent only when the backend offered email reports. */
  emailReport?: { events: CrawlReportEvents; recipients?: string[] };
}

// ---- mapping ----

const DAYS: SettingsDayOfWeek[] = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

const SOURCE_FROM_BACKEND: Record<BackendCrawlSettings['scope']['sourceMode'], CrawlSource> = {
  WebsiteUrl: 'WebsiteUrl',
  XmlSitemap: 'Sitemap',
  ExistingUrls: 'DiscoveredUrls',
};
const SOURCE_TO_BACKEND: Record<CrawlSource, string> = {
  WebsiteUrl: 'WebsiteUrl',
  Sitemap: 'XmlSitemap',
  DiscoveredUrls: 'ExistingUrls',
};

/** The backend has no optimistic-concurrency token; the page still passes one through, so a constant is used. */
const NO_VERSION = '';

/** Zones offered in the timezone picker: UTC, the saved zone and the browser's IANA list. */
function timezoneOptions(saved: string): string[] {
  const intl = Intl as unknown as { supportedValuesOf?: (key: string) => string[] };
  let zones: string[] = [];
  try {
    zones = intl.supportedValuesOf?.('timeZone') ?? [];
  } catch {
    zones = [];
  }
  return Array.from(new Set(['UTC', saved, ...zones].filter(Boolean)));
}

export function fromBackend(b: BackendCrawlSettings, discoveredUrlCount: number): CrawlSettings {
  // GAP-30: Monthly is offered on every plan; Daily needs the plan feature.
  const frequencies: SettingsFrequency[] = b.limits.dailyAllowed ? ['Daily', 'Weekly', 'Monthly'] : ['Weekly', 'Monthly'];
  return {
    websiteId: b.websiteId,
    isDefault: !b.hasSavedSettings,
    version: NO_VERSION,
    schedule: {
      enabled: b.schedule.enabled,
      frequency: b.schedule.frequency,
      dayOfWeek: b.schedule.dayOfWeek === null ? null : (DAYS[b.schedule.dayOfWeek] ?? null),
      dayOfMonth: b.schedule.dayOfMonth ?? null,
      timeOfDay: b.schedule.timeOfDay,
      timezone: b.schedule.timezone,
      nextRunAt: b.schedule.nextRunAt,
      supportedFrequencies: frequencies.includes(b.schedule.frequency) ? frequencies : [...frequencies, b.schedule.frequency],
      supportedTimezones: timezoneOptions(b.schedule.timezone),
    },
    // Only selectable registry modules are executable: Keyword Mapping has no automatic step and Audit Monitoring is always on.
    modules: b.modules.map((m) => ({
      code: m.code,
      label: m.name,
      description: m.description,
      executable: m.selectable,
      available: m.available,
      unavailableReason: m.reason,
      selected: m.selected,
    })),
    scope: {
      source: SOURCE_FROM_BACKEND[b.scope.sourceMode] ?? 'WebsiteUrl',
      sources: [
        { code: 'WebsiteUrl', available: true, reason: null },
        { code: 'Sitemap', available: true, reason: null },
        {
          code: 'DiscoveredUrls',
          available: discoveredUrlCount > 0,
          reason: discoveredUrlCount > 0 ? null : 'Run a crawl first: no URLs have been discovered for this website yet.',
        },
      ],
      websiteUrl: b.scope.websiteUrl,
      sitemapUrl: b.scope.sitemapUrl,
      discoveredUrlCount,
      maxPages: b.scope.maxPages,
      planMaxPages: b.limits.planPageLimit ?? b.limits.serverMaxPages,
      planName: null,
      maxDepth: b.scope.maxDepth,
      maxDepthLimit: b.limits.serverMaxDepth,
      includePatterns: b.scope.includePatterns,
      excludePatterns: b.scope.excludePatterns,
      respectRobotsTxt: true,
    },
    execution: {
      skipUnchanged: b.execution.skipUnchangedPages,
      avoidOverlap: b.execution.avoidOverlappingJobs,
      retryFailedPages: b.execution.retryFailedPages,
      stopAtPlanLimit: b.execution.stopAtPlanLimit,
      retryMaxAttempts: b.execution.maxRetries,
      retryDelaySeconds: null,
    },
    notifications: {
      supported: ['CrawlCompleted', 'CrawlFailed', 'PlanLimitReached'],
      crawlCompleted: b.notifications.crawlCompleted,
      crawlFailed: b.notifications.crawlFailed,
      planLimitReached: b.notifications.limitReached,
    },
    emailReport: b.emailReport ?? null,
  };
}

/** Avoid-overlap and stop-at-plan-limit are always enforced by the backend, so they are not sent. */
export function toBackend(r: UpdateCrawlSettingsRequest): BackendSaveCrawlSettingsRequest {
  const day = r.schedule.dayOfWeek === null ? -1 : DAYS.indexOf(r.schedule.dayOfWeek);
  return {
    schedule: {
      enabled: r.schedule.enabled,
      frequency: r.schedule.frequency,
      dayOfWeek: r.schedule.frequency === 'Weekly' && day >= 0 ? day : null,
      // GAP-30: only Monthly carries a day of month.
      ...(r.schedule.frequency === 'Monthly' ? { dayOfMonth: r.schedule.dayOfMonth ?? null } : {}),
      timeOfDay: r.schedule.timeOfDay,
      // Websites have no timezone of their own; null keeps the saved zone (UTC when none is saved).
      timezone: r.schedule.timezone === WEBSITE_TIMEZONE ? null : r.schedule.timezone,
    },
    modules: r.modules,
    scope: {
      sourceMode: SOURCE_TO_BACKEND[r.scope.source],
      sitemapUrl: r.scope.source === 'Sitemap' ? (r.scope.sitemapUrl ?? '') : '',
      maxPages: r.scope.maxPages,
      maxDepth: r.scope.maxDepth,
      includePatterns: r.scope.includePatterns,
      excludePatterns: r.scope.excludePatterns,
    },
    execution: {
      skipUnchangedPages: r.execution.skipUnchanged,
      retryFailedPages: r.execution.retryFailedPages,
      maxRetries: r.execution.retryMaxAttempts ?? null,
    },
    notifications: r.notifications
      ? { crawlCompleted: r.notifications.crawlCompleted, crawlFailed: r.notifications.crawlFailed, limitReached: r.notifications.planLimitReached }
      : null,
    ...(r.emailReport ? { emailReport: r.emailReport } : {}),
  };
}

/** URLs the "Existing discovered URLs" source re-crawls: pages fetched by the latest crawl when it completed (0 otherwise). */
async function discoveredUrls(websiteId: string): Promise<number> {
  try {
    const status = await getCrawlStatus(websiteId);
    return status.latestJob?.status === 'Completed' ? status.latestJob.pagesCrawled : 0;
  } catch {
    return 0;
  }
}

// ---- API ----

export async function getCrawlSettings(websiteId: string): Promise<CrawlSettings> {
  const [{ data }, discovered] = await Promise.all([
    api.get<ApiResponse<BackendCrawlSettings>>(`/v1/websites/${websiteId}/crawl-settings`),
    discoveredUrls(websiteId),
  ]);
  return fromBackend(data.payload!, discovered);
}

/** Returns the normalized settings (including the backend-computed next run). `version` is kept for the page but not sent. */
export async function updateCrawlSettings(websiteId: string, _version: string, request: UpdateCrawlSettingsRequest): Promise<CrawlSettings> {
  const [{ data }, discovered] = await Promise.all([
    api.put<ApiResponse<BackendCrawlSettings>>(`/v1/websites/${websiteId}/crawl-settings`, toBackend(request)),
    discoveredUrls(websiteId),
  ]);
  return fromBackend(data.payload!, discovered);
}
