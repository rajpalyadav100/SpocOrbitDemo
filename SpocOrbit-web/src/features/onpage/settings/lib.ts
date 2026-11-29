import { Braces, FileText, Gauge, GitCompare, Image, Layers, Lightbulb, Network, Tag, type IconComponent } from '../../../components/icons';
import type {
  CrawlReportEvents, CrawlSettings, CrawlSource, SettingsDayOfWeek, SettingsFrequency, UpdateCrawlSettingsRequest,
} from '../../../types/crawlSettings';
import { WEBSITE_TIMEZONE } from '../../../types/crawlSettings';

// DG-ON-016-FE: pure helpers for the On-Page SEO Settings page.

export const SETTINGS_SECTIONS = [
  { id: 'crawl-schedule', label: 'Crawl Schedule' },
  { id: 'auto-run-modules', label: 'Auto-Run Modules' },
  { id: 'crawl-scope', label: 'Crawl Scope' },
  { id: 'advanced-settings', label: 'Advanced Settings' },
  { id: 'notifications', label: 'Notifications' },
] as const;
export type SettingsSectionId = (typeof SETTINGS_SECTIONS)[number]['id'];
export const isSettingsSection = (v: string | null): v is SettingsSectionId => SETTINGS_SECTIONS.some((s) => s.id === v);

export const DAYS: SettingsDayOfWeek[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];
/** GAP-30: Monthly runs on day 1 .. 28 (the backend's ScheduleCalculator.MaxDayOfMonth), so every month has the day. */
export const DAYS_OF_MONTH: number[] = Array.from({ length: 28 }, (_, i) => i + 1);

export const SOURCE_LABEL: Record<CrawlSource, string> = { WebsiteUrl: 'Website URL', Sitemap: 'XML Sitemap', DiscoveredUrls: 'Existing discovered URLs' };

/** Icons for the registry codes the design shows; unknown codes fall back to Layers. Labels and descriptions always come from the backend. */
const MODULE_ICON: Record<string, IconComponent> = {
  TechnicalSeo: Layers,
  MetadataHeadings: Tag,
  ContentQuality: FileText,
  LinksImages: Image,
  Sitemaps: Network,
  StructuredData: Braces,
  KeywordMapping: Tag,
  Recommendations: Lightbulb,
  PagePerformance: Gauge,
  AuditMonitoring: GitCompare,
};
export const moduleIcon = (code: string): IconComponent => MODULE_ICON[code] ?? Layers;

/** Selectable = executable in the registry and available on the plan. */
export const isSelectable = (m: { executable: boolean; available: boolean }) => m.executable && m.available;

/** 30-minute slots, value 'HH:mm', label '02:00 AM'. */
export const TIME_SLOTS: ReadonlyArray<{ value: string; label: string }> = Array.from({ length: 48 }, (_, i) => {
  const h = Math.floor(i / 2);
  const m = i % 2 ? 30 : 0;
  const value = `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
  return { value, label: timeLabel(value) };
});

export function timeLabel(hhmm: string): string {
  const [h, m] = hhmm.split(':').map((n) => Number.parseInt(n, 10));
  if (!Number.isFinite(h) || !Number.isFinite(m)) return hhmm;
  const h12 = h % 12 === 0 ? 12 : h % 12;
  return `${String(h12).padStart(2, '0')}:${String(m).padStart(2, '0')} ${h < 12 ? 'AM' : 'PM'}`;
}

export const timezoneLabel = (tz: string) => (tz === WEBSITE_TIMEZONE ? 'Website timezone' : tz);

/** "Mon, 17 Nov 2026 at 02:00 AM". Formatting only: the value itself always comes from the backend. */
export function formatNextRun(iso: string | null | undefined): string {
  if (!iso) return 'Not scheduled';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return 'Not scheduled';
  const date = d.toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' }).replace(/^(\w+)\s/, '$1, ');
  const hh = `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
  return `${date} at ${timeLabel(hh)}`;
}

// ---- Draft (editable form state) ----

export interface SettingsDraft {
  enabled: boolean;
  frequency: SettingsFrequency;
  dayOfWeek: SettingsDayOfWeek | '';
  /** GAP-30: '1' .. '28', or '' when not chosen. */
  dayOfMonth: string;
  timeOfDay: string;
  timezone: string;
  modules: string[];
  source: CrawlSource;
  sitemapUrl: string;
  maxPages: string;
  maxDepth: string;
  includePatterns: string;
  excludePatterns: string;
  skipUnchanged: boolean;
  avoidOverlap: boolean;
  retryFailedPages: boolean;
  stopAtPlanLimit: boolean;
  retryMaxAttempts: string;
  retryDelaySeconds: string;
  crawlCompleted: boolean;
  crawlFailed: boolean;
  planLimitReached: boolean;
  /** DG-ON-017-FE: email report events and recipients (backend values only). */
  reportEvents: CrawlReportEvents;
  reportRecipients: string[];
}

const NO_REPORT_EVENTS: CrawlReportEvents = { scheduledCompleted: false, manualCompleted: false, partiallyCompleted: false, failed: false, pageLimitReached: false };

/** DG-ON-017-FE: recipients can be changed only when the backend allows it and the user is an owner/admin. */
export const canEditRecipients = (s: CrawlSettings, isAdmin: boolean): boolean =>
  isAdmin && !!s.emailReport && s.emailReport.recipientsVisible && s.emailReport.canManageRecipients;

export const splitPatterns = (raw: string): string[] => raw.split(/[,\n]/).map((p) => p.trim()).filter(Boolean);
const optNum = (v: number | null | undefined) => (v === null || v === undefined ? '' : String(v));

export function toDraft(s: CrawlSettings): SettingsDraft {
  return {
    enabled: s.schedule.enabled,
    frequency: s.schedule.frequency,
    dayOfWeek: s.schedule.dayOfWeek ?? '',
    dayOfMonth: optNum(s.schedule.dayOfMonth),
    timeOfDay: s.schedule.timeOfDay,
    timezone: s.schedule.timezone || WEBSITE_TIMEZONE,
    // Only selectable modules can stay selected.
    modules: s.modules.filter((m) => m.selected && isSelectable(m)).map((m) => m.code),
    source: s.scope.source,
    sitemapUrl: s.scope.sitemapUrl ?? '',
    maxPages: String(s.scope.maxPages),
    maxDepth: String(s.scope.maxDepth),
    includePatterns: s.scope.includePatterns.join(', '),
    excludePatterns: s.scope.excludePatterns.join(', '),
    skipUnchanged: s.execution.skipUnchanged,
    avoidOverlap: s.execution.avoidOverlap,
    retryFailedPages: s.execution.retryFailedPages,
    stopAtPlanLimit: s.execution.stopAtPlanLimit,
    retryMaxAttempts: optNum(s.execution.retryMaxAttempts),
    retryDelaySeconds: optNum(s.execution.retryDelaySeconds),
    crawlCompleted: s.notifications?.crawlCompleted ?? false,
    crawlFailed: s.notifications?.crawlFailed ?? false,
    planLimitReached: s.notifications?.planLimitReached ?? false,
    reportEvents: s.emailReport ? { ...s.emailReport.events } : NO_REPORT_EVENTS,
    reportRecipients: s.emailReport ? s.emailReport.recipients.map((r) => r.email) : [],
  };
}

export function toRequest(d: SettingsDraft, s: CrawlSettings): UpdateCrawlSettingsRequest {
  const retryConfigurable = s.execution.retryMaxAttempts !== undefined && s.execution.retryMaxAttempts !== null;
  const delayConfigurable = s.execution.retryDelaySeconds !== undefined && s.execution.retryDelaySeconds !== null;
  return {
    schedule: {
      enabled: d.enabled,
      frequency: d.frequency,
      dayOfWeek: d.frequency === 'Weekly' && d.dayOfWeek ? d.dayOfWeek : null,
      ...(d.frequency === 'Monthly' ? { dayOfMonth: d.dayOfMonth ? Number(d.dayOfMonth) : null } : {}),
      timeOfDay: d.timeOfDay,
      timezone: d.timezone,
    },
    modules: d.modules,
    scope: {
      source: d.source,
      sitemapUrl: d.source === 'Sitemap' ? d.sitemapUrl.trim() : null,
      maxPages: Number(d.maxPages),
      maxDepth: Number(d.maxDepth),
      includePatterns: splitPatterns(d.includePatterns),
      excludePatterns: splitPatterns(d.excludePatterns),
      // respectRobotsTxt is intentionally not sent: it is always enforced server-side.
    },
    execution: {
      skipUnchanged: d.skipUnchanged,
      avoidOverlap: d.avoidOverlap,
      retryFailedPages: d.retryFailedPages,
      stopAtPlanLimit: d.stopAtPlanLimit,
      ...(retryConfigurable ? { retryMaxAttempts: Number(d.retryMaxAttempts) } : {}),
      ...(delayConfigurable ? { retryDelaySeconds: Number(d.retryDelaySeconds) } : {}),
    },
    notifications: s.notifications
      ? { crawlCompleted: d.crawlCompleted, crawlFailed: d.crawlFailed, planLimitReached: d.planLimitReached }
      : null,
    // Recipients are sent only when they can be managed; otherwise the backend keeps the saved list.
    emailReport: s.emailReport
      ? { events: d.reportEvents, ...(s.emailReport.canManageRecipients && s.emailReport.recipientsVisible ? { recipients: d.reportRecipients } : {}) }
      : null,
  };
}

const normalize = (d: SettingsDraft) => ({
  ...d,
  modules: [...d.modules].sort(),
  reportRecipients: d.reportRecipients.map((r) => r.toLowerCase()).sort(),
});
export const isDirty = (a: SettingsDraft | null, b: SettingsDraft | null): boolean =>
  !!a && !!b && JSON.stringify(normalize(a)) !== JSON.stringify(normalize(b));

export const scheduleDirty = (a: SettingsDraft, b: SettingsDraft): boolean =>
  a.enabled !== b.enabled || a.frequency !== b.frequency || a.dayOfWeek !== b.dayOfWeek || a.dayOfMonth !== b.dayOfMonth || a.timeOfDay !== b.timeOfDay || a.timezone !== b.timezone;

/** Active job id from a 409 "already running" response (payload.id or errors.activeJobId), when the backend returns one. */
export function activeJobIdOf(e: unknown): string | null {
  const body = (e as { response?: { data?: { payload?: { id?: string }; errors?: Record<string, string[]> } } })?.response?.data;
  return body?.payload?.id ?? body?.errors?.activeJobId?.[0] ?? null;
}
