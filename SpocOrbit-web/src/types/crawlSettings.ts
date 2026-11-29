// DG-ON-016-FE: On-Page SEO Settings. Hand-copied from the DRAFT contract in DG-ON-016-FE-NOTES.md
// (DG-ON-016-BE is not implemented yet; reconcile during DG-ON-016 integration).

export type SettingsFrequency = 'Daily' | 'Weekly' | 'Monthly';
export type SettingsDayOfWeek = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday';
export type CrawlSource = 'WebsiteUrl' | 'Sitemap' | 'DiscoveredUrls';
export type CrawlNotificationEvent = 'CrawlCompleted' | 'CrawlFailed' | 'PlanLimitReached';
/** 'Website' means "use the website's own timezone"; any other value is an IANA zone id. */
export const WEBSITE_TIMEZONE = 'Website';

export interface CrawlSettingsSchedule {
  enabled: boolean;
  frequency: SettingsFrequency;
  dayOfWeek: SettingsDayOfWeek | null;
  /** GAP-30: 1 .. 28; set for Monthly only. */
  dayOfMonth?: number | null;
  /** 24h 'HH:mm'. */
  timeOfDay: string;
  timezone: string;
  /** Authoritative next run, computed by the backend. */
  nextRunAt: string | null;
  supportedFrequencies: SettingsFrequency[];
  supportedTimezones: string[];
}

/** One entry of the backend audit-module registry. Supporting pages (Overview, Crawl & Discovery, ...) are never in this list. */
export interface CrawlSettingsModule {
  code: string;
  label: string;
  description: string;
  executable: boolean;
  available: boolean;
  unavailableReason: string | null;
  selected: boolean;
}

export interface CrawlSourceOption {
  code: CrawlSource;
  available: boolean;
  reason: string | null;
}

export interface CrawlSettingsScope {
  source: CrawlSource;
  sources: CrawlSourceOption[];
  websiteUrl: string;
  sitemapUrl: string | null;
  discoveredUrlCount: number;
  maxPages: number;
  /** Active subscription allowance (pages per website), from backend entitlement data. */
  planMaxPages: number;
  planName?: string | null;
  maxDepth: number;
  maxDepthLimit: number;
  includePatterns: string[];
  excludePatterns: string[];
  /** Always true: enforced by product safety policy. */
  respectRobotsTxt: true;
}

export type ExecutionKey = 'skipUnchanged' | 'avoidOverlap' | 'retryFailedPages' | 'stopAtPlanLimit';

export interface CrawlSettingsExecution {
  skipUnchanged: boolean;
  avoidOverlap: boolean;
  retryFailedPages: boolean;
  stopAtPlanLimit: boolean;
  /** Present only when the backend lets the retry policy be configured. */
  retryMaxAttempts?: number | null;
  retryDelaySeconds?: number | null;
  /** Options the backend does not support yet, with the reason shown to the user. */
  unsupported?: Partial<Record<ExecutionKey, string>>;
}

export interface CrawlSettingsNotifications {
  supported: CrawlNotificationEvent[];
  crawlCompleted: boolean;
  crawlFailed: boolean;
  planLimitReached: boolean;
}

// DG-ON-017-FE: crawl completion email report. DRAFT contract (DG-ON-017-BE is not implemented; see DG-ON-017-FE-NOTES.md).
export type CrawlReportEvent = 'ScheduledCompleted' | 'ManualCompleted' | 'PartiallyCompleted' | 'Failed' | 'PageLimitReached';
export type CrawlReportEventKey = 'scheduledCompleted' | 'manualCompleted' | 'partiallyCompleted' | 'failed' | 'pageLimitReached';
export type CrawlReportEvents = Record<CrawlReportEventKey, boolean>;

export interface CrawlReportRecipient {
  email: string;
  name: string | null;
}

export interface CrawlSettingsEmailReport {
  /** Report events the backend can send; only these are shown. */
  supportedEvents: CrawlReportEvent[];
  /** False when email delivery is not configured for the platform/organization. */
  emailAvailable: boolean;
  unavailableReason: string | null;
  events: CrawlReportEvents;
  /** False when the caller may not see the recipient list (the list is then empty). */
  recipientsVisible: boolean;
  /** Backend permission to change recipients (organization members only). */
  canManageRecipients: boolean;
  maxRecipients: number;
  recipients: CrawlReportRecipient[];
}

export interface CrawlSettings {
  websiteId: string;
  /** True when no configuration is saved yet and these are server defaults. */
  isDefault: boolean;
  /** Concurrency token, sent back as If-Match. */
  version: string;
  schedule: CrawlSettingsSchedule;
  modules: CrawlSettingsModule[];
  scope: CrawlSettingsScope;
  execution: CrawlSettingsExecution;
  notifications: CrawlSettingsNotifications | null;
  /** DG-ON-017-FE: null when crawl email reports are not available. */
  emailReport: CrawlSettingsEmailReport | null;
}

export interface UpdateCrawlSettingsRequest {
  /** GAP-30: `dayOfMonth` is sent only for Monthly. */
  schedule: { enabled: boolean; frequency: SettingsFrequency; dayOfWeek: SettingsDayOfWeek | null; dayOfMonth?: number | null; timeOfDay: string; timezone: string };
  modules: string[];
  scope: {
    source: CrawlSource;
    sitemapUrl: string | null;
    maxPages: number;
    maxDepth: number;
    includePatterns: string[];
    excludePatterns: string[];
  };
  execution: {
    skipUnchanged: boolean;
    avoidOverlap: boolean;
    retryFailedPages: boolean;
    stopAtPlanLimit: boolean;
    retryMaxAttempts?: number | null;
    retryDelaySeconds?: number | null;
  };
  notifications: { crawlCompleted: boolean; crawlFailed: boolean; planLimitReached: boolean } | null;
  /** DG-ON-017-FE: `recipients` is sent only when the caller can manage them. */
  emailReport: { events: CrawlReportEvents; recipients?: string[] } | null;
}
