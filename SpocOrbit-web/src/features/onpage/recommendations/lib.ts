import { toErrorMessage } from '../../../api/client';
import type {
  AiGenerationType, AiLength, AiTone, RecAction, RecDetail, RecInput, RecListParams, RecPerformanceMetric, RecPriority, RecSource, RecStatus, RecTabKey, RecType,
} from '../../../types/recommendations';
import { fixCenterPath } from '../../fixes/lib/routes';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import { RECOMMENDATIONS_PATH } from '../lib';

// FE-ON-011: pure helpers for the Recommendations pages. Every status, permission, limit and number shown comes from the backend; nothing here decides them.

export const REC_TABS: ReadonlyArray<{ key: RecTabKey; label: string }> = [
  { key: 'overview', label: 'Overview' },
  { key: 'list', label: 'Recommendations' },
  { key: 'assistant', label: 'AI Assistant' },
  { key: 'versions', label: 'Versions & History' },
  { key: 'usage', label: 'AI Usage' },
  { key: 'settings', label: 'Settings' },
];

export const isRecTab = (v: string | null): v is RecTabKey => REC_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab or the audit changes. */
export const REC_TAB_PARAM_KEYS = ['q', 'type', 'priority', 'status', 'source', 'from', 'to', 'page', 'size', 'rec'] as const;

export const REC_TYPES: ReadonlyArray<RecType> = ['TitleMeta', 'HeadingOutline', 'ContentBrief', 'FaqIdeas', 'InternalLinks', 'Other'];
export const REC_PRIORITIES: ReadonlyArray<RecPriority> = ['High', 'Medium', 'Low'];
export const REC_STATUSES: ReadonlyArray<RecStatus> = ['Pending', 'InReview', 'Approved', 'Dismissed', 'Completed'];
export const REC_SOURCES: ReadonlyArray<RecSource> = ['Rule', 'Ai', 'RuleAndAi'];

export const AI_TYPES: ReadonlyArray<{ key: AiGenerationType; label: string }> = [
  { key: 'TitleMeta', label: 'Title & Meta' },
  { key: 'HeadingOutline', label: 'Heading Outline' },
  { key: 'ContentBrief', label: 'Content Brief' },
  { key: 'FaqIdeas', label: 'FAQ Ideas' },
  { key: 'InternalLinks', label: 'Internal Links' },
  { key: 'CustomPrompt', label: 'Custom Prompt' },
];
export const AI_TONES: ReadonlyArray<AiTone> = ['Professional', 'Friendly', 'Persuasive', 'Neutral'];
export const AI_LENGTHS: ReadonlyArray<AiLength> = ['Short', 'Standard', 'Long'];

/** Limits the form shows and checks locally; the server stays the authority. */
export const REC_TITLE_MAX = 500;
export const REC_NOTES_MAX = 1000;
export const AI_CONTEXT_MAX = 4000;

const LABELS: Readonly<Record<string, string>> = {
  TitleMeta: 'Title & Meta', HeadingOutline: 'Heading Outline', ContentBrief: 'Content Brief', FaqIdeas: 'FAQ Ideas', InternalLinks: 'Internal Links',
  CustomPrompt: 'Custom Prompt', InReview: 'In Review', Ai: 'AI', RuleAndAi: 'Rule + AI', AiGenerated: 'AI suggestion generated', VersionSaved: 'Version saved',
};
export const recLabel = (v: string): string => LABELS[v] ?? v;
export const opts = (values: ReadonlyArray<string>) => values.map((v) => ({ value: v, label: recLabel(v) }));

const oneOf = <T extends string>(v: string | null, allowed: ReadonlyArray<T>): T | undefined => allowed.find((a) => a === v);
const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/;
const dateOf = (v: string | null): string | undefined => (v && ISO_DATE.test(v) ? v : undefined);

/** Filters held in the URL. The same function feeds the table and the CSV export, so an export always matches what is on screen. */
export function recFiltersFromUrl(params: URLSearchParams, auditId?: string): Omit<RecListParams, 'pageNumber' | 'pageSize'> {
  return {
    auditId,
    search: params.get('q')?.trim() || undefined,
    type: oneOf(params.get('type'), REC_TYPES),
    priority: oneOf(params.get('priority'), REC_PRIORITIES),
    status: oneOf(params.get('status'), REC_STATUSES),
    source: oneOf(params.get('source'), REC_SOURCES),
    tag: params.get('tag')?.trim() || undefined,
    dateFrom: dateOf(params.get('from')),
    dateTo: dateOf(params.get('to')),
  };
}

export const PAGE_SIZES = [10, 25, 50] as const;
export const sizeOf = (params: URLSearchParams): number => PAGE_SIZES.find((s) => s === Number(params.get('size'))) ?? PAGE_SIZES[0];
export const pageOf = (params: URLSearchParams): number => Math.max(1, Math.floor(Number(params.get('page'))) || 1);

// ---- paths ----

const qs = (o: Record<string, string | undefined>) => {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(o)) if (v) p.set(k, v);
  return p.toString();
};

export const recDashboardPath = (websiteId: string, auditId?: string, tab: RecTabKey = 'overview'): string =>
  `${RECOMMENDATIONS_PATH}?${qs({ websiteId, auditId, tab })}`;

/** Detail URL. `from` carries the list's query string so Back restores the tab, filters and page. */
export const recDetailPath = (id: string, websiteId: string, auditId?: string, from?: string): string =>
  `${RECOMMENDATIONS_PATH}/${encodeURIComponent(id)}?${qs({ websiteId, auditId, from })}`;

export const recEditPath = (id: string, websiteId: string, auditId?: string): string =>
  `${RECOMMENDATIONS_PATH}/${encodeURIComponent(id)}/edit?${qs({ websiteId, auditId })}`;

export const recNewPath = (websiteId: string, auditId?: string): string => `${RECOMMENDATIONS_PATH}/new?${qs({ websiteId, auditId })}`;

/** Back link target; the path is ours and only the query string is taken from the URL. */
export function backToRecommendationsPath(params: URLSearchParams): string {
  const from = params.get('from');
  if (from) return `${RECOMMENDATIONS_PATH}?${from}`;
  return `${RECOMMENDATIONS_PATH}?${qs({ websiteId: params.get('websiteId') ?? undefined, auditId: params.get('auditId') ?? undefined, tab: 'list' })}`;
}

/** There is no task-creation API on the frontend, so Create Fix Task is a link into the existing Fix Center. */
export const recFixTaskPath = (websiteId: string, auditId?: string): string => fixCenterPath({ websiteId, auditId, source: 'recommendations' });

export const can = (item: { allowedActions: RecAction[] }, action: RecAction): boolean => item.allowedActions.includes(action);

// ---- display ----

/** Missing numbers read "Unavailable": the UI never turns a missing value into 0. */
export const metricText = (n: number | null | undefined, unit?: string | null): string =>
  n === null || n === undefined ? 'Unavailable' : `${n.toLocaleString()}${unit ? ` ${unit}` : ''}`;

/** Lab and Field values are different measurements: they are never merged into one list or average. */
export const splitMetrics = (metrics: RecPerformanceMetric[]) => ({
  lab: metrics.filter((m) => m.kind === 'Lab'),
  field: metrics.filter((m) => m.kind === 'Field'),
});

// ---- errors ----

/** Friendly text for a failed request. 401 is handled by the shared client; 403 is shown here because nothing listens for the forbidden event. */
export function recErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 400:
    case 422:
      return toErrorMessage(e);
    case 402:
      return 'Your plan does not allow this right now (usage limit reached). Upgrade your plan to continue.';
    case 403:
      return 'You do not have permission to do this.';
    case 404:
      return 'This recommendation, page or audit could not be found. Refresh and try again.';
    case 409:
      return `This conflicts with the current state of the recommendation. ${toErrorMessage(e)}`.trim();
    case 412:
    case 428:
      return 'This recommendation changed in the meantime. Reload it and try again.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    case 502:
    case 503:
      return 'The AI service is unavailable right now. Please try again later.';
    default:
      return toErrorMessage(e);
  }
}

/** The save payload for an existing recommendation. The status is kept as it is: saving a suggestion never approves anything. */
export function inputFromDetail(d: RecDetail, aiSuggestion: RecInput['aiSuggestion']): RecInput {
  return {
    auditId: d.auditId ?? undefined, pageUrl: d.pageUrl, type: d.type, priority: d.priority, title: d.title, notes: d.notes ?? '', status: d.status,
    assigneeId: d.assigneeId, tags: d.tags, createFixTask: false, evidenceIds: d.linkedEvidenceIds, issueIds: d.linkedIssueIds, aiSuggestion,
  };
}

/** The AI generation type that matches a recommendation type; `Other` has none (it needs a custom prompt). */
export const aiTypeOf = (t: RecType): AiGenerationType | null => (t === 'Other' ? null : t);

export type RecField = 'pageUrl' | 'type' | 'priority' | 'title' | 'notes' | 'status';
export type RecErrors = Partial<Record<RecField, string>>;
const FIELDS: ReadonlyArray<RecField> = ['pageUrl', 'type', 'priority', 'title', 'notes', 'status'];

/** Backend validation messages (`errors: { field: [messages] }`) matched to the form fields; the rest stay in the form-level alert. */
export function fieldErrorsOf(e: unknown): RecErrors {
  const errors = (e as { response?: { data?: { errors?: Record<string, string[]> } } })?.response?.data?.errors;
  const out: RecErrors = {};
  if (!errors || typeof errors !== 'object') return out;
  for (const [key, messages] of Object.entries(errors)) {
    const field = FIELDS.find((f) => f.toLowerCase() === key.toLowerCase().replace(/^.*\./, ''));
    if (field && Array.isArray(messages) && messages.length > 0) out[field] = messages.join(' ');
  }
  return out;
}

function isHttpUrl(v: string): boolean {
  try {
    const u = new URL(v);
    return u.protocol === 'http:' || u.protocol === 'https:';
  } catch {
    return false;
  }
}

/** Local checks only; everything else (duplicates, allowed status changes) is reported by the backend. */
export function validateRecommendation(input: Pick<RecInput, 'pageUrl' | 'type' | 'priority' | 'title' | 'notes' | 'status'>): RecErrors {
  const errors: RecErrors = {};
  const url = input.pageUrl.trim();
  if (!url) errors.pageUrl = 'Enter the page URL.';
  else if (!isHttpUrl(url)) errors.pageUrl = 'Enter a valid http(s) URL.';
  if (!input.type) errors.type = 'Select a recommendation type.';
  if (!input.priority) errors.priority = 'Select a priority.';
  if (!input.title.trim()) errors.title = 'Enter the recommendation.';
  else if (input.title.length > REC_TITLE_MAX) errors.title = `Use at most ${REC_TITLE_MAX} characters.`;
  if (input.notes.length > REC_NOTES_MAX) errors.notes = `Use at most ${REC_NOTES_MAX} characters.`;
  if (!input.status) errors.status = 'Select a status.';
  return errors;
}
