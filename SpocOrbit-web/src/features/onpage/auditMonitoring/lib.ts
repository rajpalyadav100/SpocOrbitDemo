import type { AmAuditStatus, AmClassification, AmHistoryItem, AmReviewStatus } from '../../../types/auditMonitoring';
import { ISSUE_STATUS_VALUES } from '../../../types/issueStatus';
import { issueStatusLabel } from '../issueStatus';
import { AUDIT_HISTORY_PATH, ISSUE_LIFECYCLE_PATH } from '../lib';

// DG-ON-013-F1: pure helpers for audit monitoring, history, comparison and issue lifecycle.

export const CLASSIFICATIONS: ReadonlyArray<AmClassification> = ['New', 'Resolved', 'Persistent', 'Regressed'];
/** Glyph + text, so a classification is never colour alone. */
export const CLASSIFICATION_GLYPH: Record<AmClassification, string> = { New: '＋', Resolved: '✓', Persistent: '＝', Regressed: '↩' };

export const AUDIT_STATUSES: ReadonlyArray<AmAuditStatus> = ['Queued', 'Running', 'Completed', 'Failed', 'Cancelled'];
export const AUDIT_TYPES = [{ value: 'Audit', label: 'Audit' }, { value: 'Manual', label: 'Manual' }, { value: 'Scheduled', label: 'Scheduled' }, { value: 'Reaudit', label: 'Re-audit' }] as const;
export const typeLabel = (t: string): string => AUDIT_TYPES.find((x) => x.value === t)?.label ?? t;
/** The four levels the backend reports. */
export const SEVERITIES = ['Critical', 'High', 'Medium', 'Low'] as const;
/** GAP-18: the unified issue status, the same set every tab offers. */
export const REVIEW_STATUSES: ReadonlyArray<AmReviewStatus> = ISSUE_STATUS_VALUES;
export const reviewStatusLabel = (s: string): string => issueStatusLabel(s);

export const PERIODS = [{ value: '7', label: 'Last 7 Days' }, { value: '30', label: 'Last 30 Days' }, { value: '90', label: 'Last 90 Days' }] as const;
export const DEFAULT_PERIOD = 30;
export const periodOf = (params: URLSearchParams): number => {
  const n = Number(params.get('period'));
  return PERIODS.some((p) => Number(p.value) === n) ? n : DEFAULT_PERIOD;
};

export const RANGES = [{ value: '7', label: 'Last 7 days' }, { value: '30', label: 'Last 30 days' }, { value: '90', label: 'Last 90 days' }, { value: '365', label: 'Last 12 months' }] as const;
/** URL value -> days, only for the offered ranges. */
export const rangeDays = (v: string | null): number | undefined => (RANGES.some((r) => r.value === v) ? Number(v) : undefined);

/** Every URL key a table or filter owns; changing tab or section drops them while website/audit context stays. */
export const AM_FILTER_KEYS = ['q', 'status', 'type', 'range', 'classification', 'severity', 'category', 'review', 'sort', 'page', 'size'] as const;

/** Validated filter value: only one of `allowed`, else undefined. */
export const oneOf = (v: string | null, allowed: ReadonlyArray<string>): string | undefined => (v && allowed.includes(v) ? v : undefined);

/** URL `sort` (`field` / `-field`) -> API sortBy + sortDirection, limited to the fields the backend sorts by. */
export function toApiSort(sort: string | undefined, fields: ReadonlyArray<string>): { sortBy?: string; sortDirection?: 'asc' | 'desc' } {
  if (!sort) return {};
  const desc = sort.startsWith('-');
  const field = desc ? sort.slice(1) : sort;
  return fields.includes(field) ? { sortBy: field, sortDirection: desc ? 'desc' : 'asc' } : {};
}

// ---- Paths (website and audit context travel in every link) ----

const qs = (o: Record<string, string | undefined>): string => {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(o)) if (v) p.set(k, v);
  const s = p.toString();
  return s ? `?${s}` : '';
};
export const historyPath = (websiteId?: string, tab?: string) => `${AUDIT_HISTORY_PATH}${qs({ websiteId, tab })}`;
export const snapshotPath = (snapshotId: string, websiteId: string, tab?: string) => `${AUDIT_HISTORY_PATH}/${snapshotId}${qs({ websiteId, tab })}`;
export const comparePath = (websiteId?: string, previousId?: string, currentId?: string) => `${AUDIT_HISTORY_PATH}/compare${qs({ websiteId, previousId, currentId })}`;
export const comparisonPath = (comparisonId: string, websiteId: string) => `${AUDIT_HISTORY_PATH}/comparisons/${comparisonId}${qs({ websiteId })}`;
export const lifecyclePath = (websiteId?: string, classification?: string) => `${ISSUE_LIFECYCLE_PATH}${qs({ websiteId, classification })}`;
export const lifecycleDetailPath = (findingId: string, websiteId: string, snapshotId?: string) => `${ISSUE_LIFECYCLE_PATH}/${findingId}${qs({ websiteId, snapshotId })}`;

// ---- Display ----

/** Short display code for an id. A missing id shows a dash instead of crashing the page. */
export const auditCode = (id: string | null | undefined): string => (id ? id.slice(0, 8).toUpperCase() : '—');
export const auditOptionLabel = (a: AmHistoryItem, formatDate: (iso: string | null) => string): string =>
  `${a.name || auditCode(a.snapshotId)} · ${formatDate(a.completedAt ?? a.startedAt)}`;
export const scoreText = (score: number | null | undefined): string => (score == null ? 'Unavailable' : String(Math.round(score * 10) / 10));
/** Only a completed audit is a usable snapshot; Queued, Running, Failed and Cancelled are never shown as complete. */
export const isCompleted = (status: AmAuditStatus): boolean => status === 'Completed';

export function percentOf(part: number, total: number): string {
  if (total <= 0) return '0%';
  return `${Math.round((part / total) * 100)}%`;
}

/** "+3", "-2", "0"; null (no value) reads as unavailable. */
export function signed(n: number | null | undefined, suffix = ''): string {
  if (n == null) return 'Unavailable';
  const r = Math.round(n * 10) / 10;
  return `${r > 0 ? '+' : ''}${r}${suffix}`;
}

/** Duration in seconds -> "1 h 24 m"; unknown -> em dash. */
export function durationText(seconds: number | null | undefined): string {
  if (seconds == null || seconds < 0) return '—';
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  const s = seconds % 60;
  if (h) return `${h} h ${m} m`;
  return m ? `${m} m ${s} s` : `${s} s`;
}

/** Result of one compared value. Scores improve upward, issue counts improve downward. */
export type MetricResult = 'Improved' | 'Declined' | 'Unchanged' | 'NotComparable';
export const RESULT_TEXT: Record<MetricResult, { glyph: string; label: string }> = {
  Improved: { glyph: '▲', label: 'Improved' },
  Declined: { glyph: '▼', label: 'Declined' },
  Unchanged: { glyph: '▬', label: 'Unchanged' },
  NotComparable: { glyph: '⚠', label: 'Not comparable' },
};
export function resultOf(delta: number | null, higherIsBetter: boolean, comparable: boolean): MetricResult {
  if (!comparable || delta == null) return 'NotComparable';
  if (delta === 0) return 'Unchanged';
  return (delta > 0) === higherIsBetter ? 'Improved' : 'Declined';
}

// ---- Compare form ----

export interface CompareErrors {
  previous?: string;
  current?: string;
  form?: string;
}

/** Previous and current are required, different, completed, and share a website (the selectors list one website only). */
export function validateCompare(previous: AmHistoryItem | undefined, current: AmHistoryItem | undefined): CompareErrors {
  const e: CompareErrors = {};
  if (!previous) e.previous = 'Select the previous audit.';
  if (!current) e.current = 'Select the current audit.';
  if (previous && current) {
    if (previous.snapshotId === current.snapshotId) e.form = 'Previous and current audits must be different.';
    else if (!isCompleted(previous.auditStatus) || !isCompleted(current.auditStatus)) e.form = 'Both audits must be completed to be compared.';
  }
  return e;
}

/** Rule-set difference between the two selected audits, or null when they match or a version is unknown. */
export function ruleSetNotice(previous: AmHistoryItem | undefined, current: AmHistoryItem | undefined): string | null {
  if (!previous?.ruleSetVersion || !current?.ruleSetVersion) return null;
  return previous.ruleSetVersion === current.ruleSetVersion ? null
    : `These audits used different rule-set versions (${previous.ruleSetVersion} and ${current.ruleSetVersion}). Some categories cannot be compared directly.`;
}

// ---- Shared list filters ----

export const classificationOptions = CLASSIFICATIONS.map((c) => ({ value: c, label: c }));
export const severityOptions = SEVERITIES.map((s) => ({ value: s, label: s }));
export const reviewOptions = REVIEW_STATUSES.map((s) => ({ value: s, label: reviewStatusLabel(s) }));

// ---- Design gap 6: Issue Lifecycle filters (values the backend accepts) ----

/** Severity labels of current findings (Critical is not produced yet, so it is not offered). */
export const LIFECYCLE_SEVERITIES: ReadonlyArray<string> = ['High', 'Medium', 'Low'];
/** The persisted finding categories (backend SeoCategory names). */
export const LIFECYCLE_CATEGORIES: ReadonlyArray<string> = ['Content', 'Indexability', 'Links', 'Media', 'Security', 'StructuredData', 'CanonicalRedirects'];
export const LIFECYCLE_SORT_FIELDS: ReadonlyArray<string> = ['lastDetected', 'firstDetected', 'ruleCode', 'classification', 'severity'];
/** "StructuredData" -> "Structured Data"; "CanonicalRedirects" -> "Canonical & Redirects" (the label used by Technical SEO). */
export const spacedCategory = (c: string): string => (c === 'CanonicalRedirects' ? 'Canonical & Redirects' : c.replace(/([a-z])([A-Z])/g, '$1 $2'));
