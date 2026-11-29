import type { PerfPriority, PerfRecMetric } from '../../../../types/performance';
import type {
  ComparisonRow, CreateFixPlanRequest, FixItemStatus, FixPlanItemInput, FixResult, ImprovementEventType, PerfComparison,
} from '../../../../types/performanceFix';
import { httpStatusOf } from '../../../verification/lib';
import { PERFORMANCE_PATH } from '../../lib';
import { perfErrorMessage } from '../lib';

// FE-ON-012-F2: pure helpers for fix plans, the checklist, comparison and improvement history. The server owns progress and compatibility;
// the UI re-checks compatibility defensively and never shows an improvement it cannot support.

// ---- paths (website and audit travel with every link so the context survives the whole improvement workflow) ----

export const FIX_PLANS_PATH = `${PERFORMANCE_PATH}/fix-plans`;

function withContext(path: string, websiteId: string, auditId?: string, extra?: Record<string, string | undefined>): string {
  const p = new URLSearchParams({ websiteId });
  if (auditId) p.set('auditId', auditId);
  for (const [k, v] of Object.entries(extra ?? {})) if (v) p.set(k, v);
  return `${path}?${p.toString()}`;
}

export const fixPlansPath = (websiteId: string, auditId?: string, extra?: Record<string, string | undefined>) => withContext(FIX_PLANS_PATH, websiteId, auditId, extra);
export const fixPlanPath = (planId: string, websiteId: string, auditId?: string, sub?: 'history') =>
  withContext(`${FIX_PLANS_PATH}/${planId}${sub ? `/${sub}` : ''}`, websiteId, auditId);
export const fixItemPath = (planId: string, itemId: string, websiteId: string, auditId?: string, tab?: GuideTabKey) =>
  withContext(`${FIX_PLANS_PATH}/${planId}/items/${itemId}`, websiteId, auditId, { tab: tab && tab !== 'guide' ? tab : undefined });
export const pageRecsPath = (pageId: string, websiteId: string, auditId?: string, extra?: Record<string, string | undefined>) =>
  withContext(`${PERFORMANCE_PATH}/pages/${pageId}/recommendations`, websiteId, auditId, extra);
export const comparisonPath = (pageId: string, websiteId: string, auditId?: string, extra?: Record<string, string | undefined>) =>
  withContext(`${PERFORMANCE_PATH}/pages/${pageId}/comparison`, websiteId, auditId, extra);
export const improvementHistoryPath = (pageId: string, websiteId: string, auditId?: string) =>
  withContext(`${PERFORMANCE_PATH}/pages/${pageId}/improvement-history`, websiteId, auditId);

// ---- statuses ----

export const FIX_STATUSES: ReadonlyArray<FixItemStatus> = ['Pending', 'InProgress', 'Completed', 'Blocked', 'Deferred'];
export const FIX_STATUS_LABEL: Record<FixItemStatus, string> = { Pending: 'Pending', InProgress: 'In Progress', Completed: 'Completed', Blocked: 'Blocked', Deferred: 'Deferred' };
export const FIX_STATUS_GLYPH: Record<FixItemStatus, string> = { Pending: '○', InProgress: '◐', Completed: '✓', Blocked: '⛔', Deferred: '⏸' };
export const FIX_STATUS_OPTIONS = FIX_STATUSES.map((s) => ({ value: s, label: FIX_STATUS_LABEL[s] }));
export const isFixStatus = (v: string | null | undefined): v is FixItemStatus => FIX_STATUSES.some((s) => s === v);

export const FIX_PRIORITY_OPTIONS = (['High', 'Medium', 'Low'] as const).map((p) => ({ value: p, label: p }));
export const FIX_METRIC_OPTIONS = (['LCP', 'INP', 'CLS', 'Other'] as const).map((m) => ({ value: m, label: m === 'Other' ? 'Other' : m }));

export const GUIDE_TABS = [
  { key: 'guide', label: 'Implementation Guide' },
  { key: 'code', label: 'Code Example' },
  { key: 'resources', label: 'Resources' },
  { key: 'before-after', label: 'Before/After Example' },
] as const;
export type GuideTabKey = (typeof GUIDE_TABS)[number]['key'];
export const isGuideTab = (v: string | null): v is GuideTabKey => GUIDE_TABS.some((t) => t.key === v);

export const EVENT_TYPE_LABEL: Record<ImprovementEventType, string> = {
  InitialAudit: 'Initial audit', IssuesDetected: 'Performance issues detected', RecommendationsGenerated: 'Recommendations generated', FixPlanCreated: 'Fix plan created',
  ChecklistUpdated: 'Checklist item updated', FixCompleted: 'Fix completed', ReauditExecuted: 'Re-audit executed', ComparisonCreated: 'Before/after comparison',
  Improvement: 'Performance improvement', Regression: 'Performance regression',
  Audit: 'Performance audit', FixPlanUpdated: 'Fix plan updated', ReauditRequested: 'Re-audit requested',
};
export const EVENT_TYPES = Object.keys(EVENT_TYPE_LABEL) as ImprovementEventType[];
export const isEventType = (v: string | null): v is ImprovementEventType => EVENT_TYPES.some((t) => t === v);

/** The plan's priority split and effort split for the review panel; counts only, no scoring. */
export function countBy<T extends string>(values: ReadonlyArray<T>, order: ReadonlyArray<T>): Array<{ key: T; count: number }> {
  return order.map((key) => ({ key, count: values.filter((v) => v === key).length }));
}
export const PRIORITY_ORDER: ReadonlyArray<PerfPriority> = ['High', 'Medium', 'Low'];

// ---- errors ----

/** Perf error text plus the concurrency cases of the checklist (If-Match). */
export function fixErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 412:
    case 428:
      return 'This task was changed by someone else. Reload the checklist to see the latest version, then try again.';
    default:
      return perfErrorMessage(e);
  }
}

// ---- validation ----

export interface CreatePlanValues { name: string; baselineAuditId: string; targetScore: string; description: string; recommendationIds: string[] }
export interface CreatePlanErrors { name?: string; baselineAuditId?: string; targetScore?: string; description?: string; recommendations?: string }

/** Whole number 0-100, or empty. Returns the number (null when empty) or an error text. */
export function parseTargetScore(raw: string): { value: number | null; error?: string } {
  const t = raw.trim();
  if (!t) return { value: null };
  const n = Number(t);
  if (!Number.isInteger(n) || n < 0 || n > 100) return { value: null, error: 'Enter a whole number from 0 to 100.' };
  return { value: n };
}

export function validateCreatePlan(v: CreatePlanValues): CreatePlanErrors {
  const e: CreatePlanErrors = {};
  if (!v.name.trim()) e.name = 'Enter a plan name.';
  else if (v.name.trim().length > 120) e.name = 'Use 120 characters or fewer.';
  if (!v.baselineAuditId) e.baselineAuditId = 'Select the baseline audit.';
  const t = parseTargetScore(v.targetScore);
  if (t.error) e.targetScore = t.error;
  if (v.description.length > 1000) e.description = 'Use 1,000 characters or fewer.';
  if (v.recommendationIds.length === 0) e.recommendations = 'Select at least one recommendation.';
  return e;
}

export function toCreateRequest(v: CreatePlanValues, pageId: string): CreateFixPlanRequest {
  return {
    name: v.name.trim(), pageId, baselineAuditId: v.baselineAuditId, targetScore: parseTargetScore(v.targetScore).value,
    description: v.description.trim() || null, recommendationIds: v.recommendationIds,
  };
}

export interface ItemValues {
  title: string; recommendationId: string; metric: PerfRecMetric; priority: PerfPriority; effort: PerfPriority;
  instructions: string; assignedUserId: string; status: FixItemStatus; notes: string;
}
export interface ItemErrors { title?: string; instructions?: string; notes?: string; status?: string }

export function validateItem(v: ItemValues): ItemErrors {
  const e: ItemErrors = {};
  if (!v.title.trim()) e.title = 'Enter a task title.';
  else if (v.title.trim().length > 200) e.title = 'Use 200 characters or fewer.';
  if (!isFixStatus(v.status)) e.status = 'Select a status.';
  if (v.instructions.length > 4000) e.instructions = 'Use 4,000 characters or fewer.';
  if (v.notes.length > 2000) e.notes = 'Use 2,000 characters or fewer.';
  return e;
}

export const toItemInput = (v: ItemValues): FixPlanItemInput => ({
  title: v.title.trim(), recommendationId: v.recommendationId || null, metric: v.metric, priority: v.priority, effort: v.effort,
  instructions: v.instructions.trim() || null, assignedUserId: v.assignedUserId || null, status: v.status, notes: v.notes.trim() || null,
});

// ---- comparison ----

const unitText = (unit: string | null) => (unit ? ` ${unit}` : '');
const round = (n: number) => Math.round(n * 1000) / 1000;

export const METRIC_LABEL: Record<ComparisonRow['metric'], string> = {
  Score: 'Performance Score', LCP: 'LCP', INP: 'INP', CLS: 'CLS', FCP: 'FCP', TTFB: 'TTFB', SpeedIndex: 'Speed Index', TBT: 'TBT',
};

export const valueText = (v: number | null, unit: string | null): string => (v === null || v === undefined ? 'Unavailable' : `${round(v)}${unitText(unit)}`);

/** Higher is better only for the score; for every timing / layout-shift metric a lower value is better. */
const higherIsBetter = (m: ComparisonRow['metric']) => m === 'Score';

export interface RowOutcome { difference: number | null; result: FixResult | null; differenceText: string; percentText: string | null }

/** Difference and result for one metric. A missing side gives no difference and no result; a percentage is shown only when the baseline is above 0. */
export function compareRow(row: ComparisonRow): RowOutcome {
  if (row.before === null || row.before === undefined || row.after === null || row.after === undefined) {
    return { difference: null, result: null, differenceText: 'Unavailable', percentText: null };
  }
  const difference = round(row.after - row.before);
  const result: FixResult = difference === 0 ? 'Unchanged' : (difference > 0) === higherIsBetter(row.metric) ? 'Improved' : 'Regressed';
  const sign = difference > 0 ? '+' : difference < 0 ? '−' : '';
  const percentText = row.before > 0 && difference !== 0 ? `${sign}${Math.abs(round((difference / row.before) * 100)).toFixed(1)}%` : null;
  return { difference, result, differenceText: `${sign}${Math.abs(difference)}${unitText(row.unit)}`, percentText };
}

export const RESULT_GLYPH: Record<FixResult, string> = { Improved: '▲', Regressed: '▼', Unchanged: '＝' };

/**
 * Why a comparison cannot be made, or null when it can. Lab and Field are never equivalent; device and measurement type must match,
 * and the provider must match when both sides name one.
 */
export function incompatibleReason(c: PerfComparison, pageId: string): string | null {
  if (!c.compatible) return c.incompatibleReason?.trim() || 'The server could not match these two measurements.';
  if (c.pageId !== pageId) return 'These measurements belong to a different page.';
  const { baseline: b, current: a } = c;
  if (!b.measurementType || !a.measurementType) return 'The measurement type (Lab or Field) is unavailable for one of the audits.';
  if (b.measurementType !== a.measurementType) return `A ${b.measurementType} measurement cannot be compared with a ${a.measurementType} measurement.`;
  if (!b.device || !a.device) return 'The device is unavailable for one of the audits.';
  if (b.device !== a.device) return `The baseline was measured on ${b.device} and the re-audit on ${a.device}.`;
  if (b.source && a.source && b.source !== a.source) return `The baseline used ${b.source} and the re-audit used ${a.source}.`;
  return null;
}

// ---- code display ----

export type CodeTokenKind = 'comment' | 'string' | 'number' | 'keyword' | 'tag' | 'plain';
const CODE_TOKEN = /(\/\*[\s\S]*?\*\/|<!--[\s\S]*?-->|\/\/[^\n]*)|("(?:[^"\\\n]|\\.)*"|'(?:[^'\\\n]|\\.)*'|`(?:[^`\\]|\\.)*`)|\b(\d+(?:\.\d+)?)\b|\b(const|let|var|function|return|if|else|import|from|export|async|await|new|class)\b|(<\/?[a-zA-Z][\w-]*)/g;

/** Splits code into display tokens for syntax colouring. The text is never changed, and it is rendered as React text (no HTML string). */
export function tokenizeCode(code: string): Array<{ text: string; kind: CodeTokenKind }> {
  const out: Array<{ text: string; kind: CodeTokenKind }> = [];
  let last = 0;
  for (const m of code.matchAll(CODE_TOKEN)) {
    const at = m.index ?? 0;
    if (at > last) out.push({ text: code.slice(last, at), kind: 'plain' });
    out.push({ text: m[0], kind: m[1] ? 'comment' : m[2] ? 'string' : m[3] ? 'number' : m[4] ? 'keyword' : 'tag' });
    last = at + m[0].length;
  }
  if (last < code.length) out.push({ text: code.slice(last), kind: 'plain' });
  return out;
}

// ---- URL helpers ----

export const FIX_PAGE_SIZE = 10;
