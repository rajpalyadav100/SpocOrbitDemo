import { toErrorMessage } from '../../../api/client';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import { isEmail } from '../../auth/validation';
import { PERFORMANCE_PATH } from '../lib';
import type {
  PerfAudit, PerfCwvName, PerfDevice, PerfMeasurement, PerfMetric, PerfPageListParams, PerfPriority, PerfRating, PerfRecListParams, PerfRecMetric,
  PerfReportRequest, PerfSchedule, PerfSettings,
} from '../../../types/performance';

// FE-ON-012-F1: pure helpers for Page Performance & Core Web Vitals. Values are the server's; ratings too, except the PageSpeed Insights fallback below
// (psiRating) for rows the server sent without one.

// ---- tabs and paths ----

export const PERF_TABS = [
  { key: 'overview', label: 'Overview' },
  { key: 'pages', label: 'Pages' },
  { key: 'core-web-vitals', label: 'Core Web Vitals' },
  { key: 'recommendations', label: 'Recommendations' },
  { key: 'reports', label: 'Reports' },
  { key: 'schedule', label: 'Schedule' },
  { key: 'settings', label: 'Settings' },
] as const;
export type PerfTabKey = (typeof PERF_TABS)[number]['key'];
export const isPerfTab = (v: string | null): v is PerfTabKey => PERF_TABS.some((t) => t.key === v);

export const PERF_DETAIL_TABS = [
  { key: 'overview', label: 'Overview' },
  { key: 'metrics', label: 'Metrics' },
  { key: 'issues', label: 'Issues' },
  { key: 'recommendations', label: 'Recommendations' },
  { key: 'history', label: 'History' },
] as const;
export type PerfDetailTabKey = (typeof PERF_DETAIL_TABS)[number]['key'];
export const isPerfDetailTab = (v: string | null): v is PerfDetailTabKey => PERF_DETAIL_TABS.some((t) => t.key === v);

/** Query keys owned by one tab; they are cleared when the tab or the audit changes. Website, audit and tab are never cleared by a filter. */
export const PERF_TAB_PARAM_KEYS = ['q', 'device', 'source', 'type', 'status', 'metric', 'sort', 'dir', 'page', 'size', 'range', 'view', 'pageId', 'series'] as const;

/** Overview / tab URL: `?websiteId=&auditId=&tab=`. */
export function performancePath(websiteId: string, auditId?: string, tab?: PerfTabKey, extra?: Record<string, string | undefined>): string {
  const p = new URLSearchParams({ websiteId });
  if (auditId) p.set('auditId', auditId);
  if (tab && tab !== 'overview') p.set('tab', tab);
  for (const [k, v] of Object.entries(extra ?? {})) if (v) p.set(k, v);
  return `${PERFORMANCE_PATH}?${p.toString()}`;
}

/** Page detail URL; the website and audit travel with it so the context survives the whole improvement workflow. */
export function performanceDetailPath(pageId: string, websiteId: string, auditId?: string, tab?: PerfDetailTabKey): string {
  const p = new URLSearchParams({ websiteId });
  if (auditId) p.set('auditId', auditId);
  if (tab && tab !== 'overview') p.set('tab', tab);
  return `${PERFORMANCE_PATH}/pages/${pageId}?${p.toString()}`;
}

// ---- labels and formatting ----

const LABELS: Record<string, string> = { NeedsImprovement: 'Needs Improvement', InReview: 'In Review', Pagewise: 'Page-wise', SpeedIndex: 'Speed Index', TBT: 'Total Blocking Time' };
export const perfLabel = (v: string): string => LABELS[v] ?? v;

export const RATING_LABEL: Record<PerfRating, string> = { Good: 'Good', NeedsImprovement: 'Needs Improvement', Poor: 'Poor' };

/**
 * Google PageSpeed Insights bands, used only when the server sent no rating (the overview summary rows carry none).
 * Score: 90–100 good, 50–89 needs improvement, 0–49 poor. Vitals: value <= good is Good, <= poor is Needs Improvement (boundary belongs to the better class,
 * same as the backend PerformanceClassifier). Metrics without a published band stay unrated.
 */
const PSI_BANDS: Partial<Record<PerfMetric['name'], { good: number; poor: number }>> = {
  LCP: { good: 2500, poor: 4000 }, INP: { good: 200, poor: 500 }, CLS: { good: 0.1, poor: 0.25 }, FCP: { good: 1800, poor: 3000 }, TTFB: { good: 800, poor: 1800 },
};

export function psiRating(name: PerfMetric['name'] | null | undefined, value: number | null | undefined): PerfRating | null {
  if (value === null || value === undefined || !name) return null;
  if (name === 'Score') return value >= 90 ? 'Good' : value >= 50 ? 'NeedsImprovement' : 'Poor';
  const b = PSI_BANDS[name];
  if (!b) return null;
  return value <= b.good ? 'Good' : value <= b.poor ? 'NeedsImprovement' : 'Poor';
}

/** The server's rating when it sent one, otherwise the PageSpeed Insights band for the value. */
export const ratingOf = (m: Pick<PerfMetric, 'name' | 'value' | 'rating'> | null | undefined): PerfRating | null =>
  m ? m.rating ?? psiRating(m.name, m.value) : null;

export const REPORT_TYPE_LABEL: Record<string, string> = {
  PagePerformance: 'Page Performance Report',
  CoreWebVitals: 'Core Web Vitals Report',
  PageWisePerformance: 'Page-wise Performance Report',
  ImprovementRecommendations: 'Performance Improvement Recommendations Report',
};
export const FORMAT_LABEL: Record<string, string> = { Pdf: 'PDF', Xlsx: 'Excel (XLSX)', Csv: 'CSV' };

/** "2.1 s" / "0.03" / "68". A missing value is "Unavailable", never 0. */
export function metricValueText(m: Pick<PerfMetric, 'value' | 'unit'> | null | undefined): string {
  if (!m || m.value === null || m.value === undefined) return 'Unavailable';
  const round = (v: number, d: number) => String(Math.round(v * 10 ** d) / 10 ** d);
  // Presentation only: 20602.442 ms reads as "20.6 s", 32.871794 as "32.87"; the stored value is untouched.
  if (m.unit === 'ms') return m.value >= 1000 ? `${round(m.value / 1000, 1)} s` : `${round(m.value, 0)} ms`;
  const n = Number.isInteger(m.value) ? String(m.value) : round(m.value, Math.abs(m.value) < 1 ? 3 : 2);
  return m.unit ? `${n} ${m.unit}` : n;
}

export const isUnavailable = (m: Pick<PerfMetric, 'value'> | null | undefined): boolean => !m || m.value === null || m.value === undefined;

/** Why a metric is missing, for the tooltip / helper text. */
export const unavailableText = (m: Pick<PerfMetric, 'unavailableReason'> | null | undefined): string =>
  m?.unavailableReason?.trim() || 'The provider did not return this metric for this page.';

/** DG-ON-012: field rows whose source ends in "(origin)" are site-wide CrUX data, used because the page itself has too little real-user traffic. */
export const isOriginData = (m: Pick<PerfMetric, 'source'> | null | undefined): boolean => !!m?.source?.endsWith('(origin)');
export const ORIGIN_NOTE = 'Site-wide real-user data: this page has too little traffic for its own Chrome UX Report data.';

/** "Mobile · Lab · PageSpeed Insights", skipping parts the server did not send. */
export const contextText = (m: Pick<PerfMetric, 'device' | 'measurementType' | 'source'>): string =>
  [m.device, m.measurementType, m.source].filter(Boolean).join(' · ');

export function gainText(min: number | null, max: number | null): string {
  if (min === null && max === null) return 'Unavailable';
  if (min !== null && max !== null) return min === max ? `+${min} pts` : `+${min}–${max} pts`;
  return `+${min ?? max} pts`;
}

export const toDateInput = (iso: string): string => iso.slice(0, 10);

// ---- URL filters ----

const oneOf = <T extends string>(v: string | null, allowed: ReadonlyArray<T>): T | undefined => allowed.find((a) => a === v);
export const PERF_DEVICES: ReadonlyArray<PerfDevice> = ['Mobile', 'Desktop'];
export const PERF_MEASUREMENTS: ReadonlyArray<PerfMeasurement> = ['Lab', 'Field'];
export const PERF_RATINGS: ReadonlyArray<PerfRating> = ['Good', 'NeedsImprovement', 'Poor'];
export const PERF_CWV: ReadonlyArray<PerfCwvName> = ['LCP', 'INP', 'CLS'];
export const PERF_PAGE_SIZES = [10, 25, 50] as const;
const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/;
export const dateOf = (v: string | null): string | undefined => (v && ISO_DATE.test(v) ? v : undefined);

/** Same function feeds the table and the CSV export, so an export always matches what is on screen. */
export function perfPageFiltersFromUrl(params: URLSearchParams, auditId?: string): Omit<PerfPageListParams, 'pageNumber' | 'pageSize'> {
  return {
    auditId,
    search: params.get('q')?.trim() || undefined,
    device: oneOf(params.get('device'), PERF_DEVICES),
    source: params.get('source') || undefined,
    measurementType: oneOf(params.get('type'), PERF_MEASUREMENTS),
    status: oneOf(params.get('status'), PERF_RATINGS),
    metric: oneOf(params.get('metric'), PERF_CWV),
    sort: oneOf(params.get('sort'), ['score', 'measuredAt'] as const),
    direction: oneOf(params.get('dir'), ['asc', 'desc'] as const),
  };
}

export const perfPageNumber = (params: URLSearchParams): number => Math.max(1, Math.floor(Number(params.get('page'))) || 1);
export const perfPageSize = (params: URLSearchParams): number => {
  const n = Number(params.get('size'));
  return (PERF_PAGE_SIZES as ReadonlyArray<number>).includes(n) ? n : 10;
};

export const PERF_REC_TABS: ReadonlyArray<{ key: 'All' | PerfRecMetric; label: string }> = [
  { key: 'All', label: 'All' }, { key: 'LCP', label: 'LCP' }, { key: 'INP', label: 'INP' }, { key: 'CLS', label: 'CLS' }, { key: 'Other', label: 'Other' },
];
export function perfRecFiltersFromUrl(params: URLSearchParams, auditId?: string, pageId?: string): Omit<PerfRecListParams, 'pageNumber' | 'pageSize'> {
  return { auditId, pageId, metric: oneOf(params.get('metric'), ['LCP', 'INP', 'CLS', 'Other'] as const) };
}

export const PRIORITIES: ReadonlyArray<PerfPriority> = ['High', 'Medium', 'Low'];

// ---- audits ----

export const isActiveAudit = (a: Pick<PerfAudit, 'status'> | null | undefined): boolean => a?.status === 'Queued' || a?.status === 'Running';

export function auditLabel(a: PerfAudit): string {
  const d = new Date(a.requestedAt);
  const date = d.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
  return `AUD-${a.id.slice(0, 8).toUpperCase()} (${date}${a.status === 'Completed' ? '' : `, ${a.status}`})`;
}

// ---- errors ----

/** Friendly text for a failed request. 401 is handled by the shared client; 403 is shown here because nothing listens for the forbidden event. */
export function perfErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 400:
    case 422:
      return toErrorMessage(e);
    case 402:
      return 'Your plan limit for performance audits has been reached. Upgrade your plan to continue.';
    case 403:
      return 'You do not have permission to do this.';
    case 404:
      return 'This website, page or audit could not be found. Refresh and try again.';
    case 409:
      return `This conflicts with the current state. ${toErrorMessage(e)}`.trim();
    case 429: {
      const wait = retryAfterSeconds(e);
      return `The performance provider rate limit was reached. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    case 502:
    case 503:
    case 504:
      return 'The performance provider is unavailable right now. Try again later.';
    default:
      return toErrorMessage(e);
  }
}

// ---- validation (limits come from the server) ----

export interface SettingsErrors { crawlLimitPerRun?: string; retentionDays?: string; defaultFrequency?: string }

export function validateSettings(s: PerfSettings): SettingsErrors {
  const e: SettingsErrors = {};
  if (!Number.isInteger(s.crawlLimitPerRun) || s.crawlLimitPerRun < 1) e.crawlLimitPerRun = 'Enter a whole number, 1 or more.';
  else if (s.crawlLimitMax !== null && s.crawlLimitPerRun > s.crawlLimitMax) e.crawlLimitPerRun = `Your plan allows at most ${s.crawlLimitMax} pages per run.`;
  if (!Number.isInteger(s.retentionDays) || s.retentionDays < 1) e.retentionDays = 'Enter a whole number of days, 1 or more.';
  else if (s.retentionMaxDays !== null && s.retentionDays > s.retentionMaxDays) e.retentionDays = `Your plan keeps audits for at most ${s.retentionMaxDays} days.`;
  if (!s.allowedFrequencies.includes(s.defaultFrequency)) e.defaultFrequency = 'This frequency is not included in your plan.';
  return e;
}

export interface ScheduleErrors { frequency?: string; time?: string; timezone?: string; recipients?: string; pageId?: string }

export function validateSchedule(s: PerfSchedule): ScheduleErrors {
  const e: ScheduleErrors = {};
  if (!s.enabled) return e;
  if (!s.allowedFrequencies.includes(s.frequency)) e.frequency = 'This frequency is not included in your plan.';
  if (!/^([01]\d|2[0-3]):[0-5]\d$/.test(s.time)) e.time = 'Enter a time as HH:MM.';
  if (!s.timezone.trim()) e.timezone = 'Select a timezone.';
  if (s.recipients.length === 0) e.recipients = 'Add at least one recipient.';
  else if (s.recipients.some((r) => !isEmail(r))) e.recipients = 'Every recipient must be a valid email address.';
  else if (s.maxRecipients !== null && s.recipients.length > s.maxRecipients) e.recipients = `Your plan allows at most ${s.maxRecipients} recipients.`;
  if (s.pageScope === 'Selected' && !s.pageId) e.pageId = 'Choose the page to audit.';
  return e;
}

export interface ReportErrors { reportType?: string; dateRange?: string; format?: string }

export function validateReport(r: PerfReportRequest): ReportErrors {
  const e: ReportErrors = {};
  if (!r.reportType) e.reportType = 'Select a report type.';
  if (r.from && r.to && r.from > r.to) e.dateRange = 'The start date must be on or before the end date.';
  if (!r.format) e.format = 'Select a format.';
  return e;
}

// ---- shared tab props and trend ranges ----

/** What every tab gets: the website / audit context plus the URL-held filters. `update` merges a patch (undefined removes a key) and must be stable. */
export interface PerfTabProps {
  websiteId: string;
  auditId?: string;
  params: URLSearchParams;
  update: (patch: Record<string, string | undefined>) => void;
  /** Bumped after an audit or a write so tabs read the backend again; nothing is patched locally. */
  version: number;
  canWrite: boolean;
}

/** Date ranges the trend can show. The server returns only what exists for the range. */
export const PERF_RANGES: ReadonlyArray<{ value: string; label: string }> = [
  { value: '7d', label: 'Last 7 days' },
  { value: '30d', label: 'Last 30 days' },
  { value: '90d', label: 'Last 90 days' },
];
export const rangeOf = (v: string | null): string => PERF_RANGES.find((r) => r.value === v)?.value ?? '7d';
