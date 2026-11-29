import { toErrorMessage } from '../../../api/client';
import type {
  KmCandidateListParams, KmChangeType, KmExportParams, KmHistoryListParams, KmImpact, KmIntent, KmMappingInput, KmMappingListParams, KmTabKey,
} from '../../../types/keywordMapping';
import { fixCenterPath } from '../../fixes/lib/routes';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import { KEYWORD_MAPPING_PATH } from '../lib';

// FE-ON-010: pure helpers for the Keyword Mapping pages. Paging, badge and save-file helpers are shared with Metadata Analysis (`../metadata/lib`);
// the write-role check comes from Links & Images (`../linksImages/lib`). Nothing here detects cannibalization: every candidate, score and signal is the backend's.

export const KM_TABS: ReadonlyArray<{ key: KmTabKey; label: string }> = [
  { key: 'overview', label: 'Overview' },
  { key: 'mapping', label: 'Keyword Mapping' },
  { key: 'cannibalization', label: 'Cannibalization' },
  { key: 'history', label: 'Mapping History' },
];

export const isKmTab = (v: string | null): v is KmTabKey => KM_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab or the audit changes. */
export const KM_TAB_PARAM_KEYS = ['q', 'status', 'intent', 'impact', 'similarity', 'changeType', 'by', 'from', 'to', 'sort', 'page', 'size'] as const;

export const INTENTS: ReadonlyArray<KmIntent> = ['Informational', 'Transactional', 'Commercial', 'Navigational'];
export const MAPPING_STATUSES = ['Mapped', 'NotMapped'] as const;
export const CANDIDATE_STATUSES = ['Open', 'InReview', 'Accepted', 'Dismissed', 'Resolved'] as const;
export const IMPACTS: ReadonlyArray<KmImpact> = ['High', 'Medium', 'Low'];
export const CHANGE_TYPES: ReadonlyArray<KmChangeType> = ['Created', 'Updated', 'Removed'];

/** The similarity filter is a set of ranges, sent as min/max percent. */
export const SIMILARITY_RANGES: ReadonlyArray<{ value: string; label: string; min: number; max?: number }> = [
  { value: 'high', label: '80–100%', min: 80 },
  { value: 'medium', label: '60–79%', min: 60, max: 79 },
  { value: 'low', label: 'Below 60%', min: 0, max: 59 },
];

const LABELS: Readonly<Record<string, string>> = { NotMapped: 'Not Mapped', InReview: 'In Review' };
export const kmLabel = (v: string): string => LABELS[v] ?? v;

export const opts = (values: ReadonlyArray<string>) => values.map((v) => ({ value: v, label: kmLabel(v) }));

const oneOf = <T extends string>(v: string | null, allowed: ReadonlyArray<T>): T | undefined => allowed.find((a) => a === v);
const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/;
const dateOf = (v: string | null): string | undefined => (v && ISO_DATE.test(v) ? v : undefined);

type Without<T> = Omit<T, 'pageNumber' | 'pageSize'>;

/** Filters held in the URL. The same functions feed the table and the CSV export, so an export always matches what is on screen. */
export function mappingFiltersFromUrl(params: URLSearchParams): Without<KmMappingListParams> {
  return { search: params.get('q')?.trim() || undefined, status: oneOf(params.get('status'), MAPPING_STATUSES), intent: oneOf(params.get('intent'), INTENTS) };
}

export function candidateFiltersFromUrl(params: URLSearchParams): Without<KmCandidateListParams> {
  const range = SIMILARITY_RANGES.find((r) => r.value === params.get('similarity'));
  return {
    search: params.get('q')?.trim() || undefined, intent: oneOf(params.get('intent'), INTENTS), status: oneOf(params.get('status'), CANDIDATE_STATUSES),
    impact: oneOf(params.get('impact'), IMPACTS), minSimilarity: range?.min, maxSimilarity: range?.max,
  };
}

export function historyFiltersFromUrl(params: URLSearchParams): Without<KmHistoryListParams> {
  return {
    search: params.get('q')?.trim() || undefined, changeType: oneOf(params.get('changeType'), CHANGE_TYPES), changedBy: params.get('by')?.trim() || undefined,
    dateFrom: dateOf(params.get('from')), dateTo: dateOf(params.get('to')),
  };
}

export const exportParamsFromUrl = (scope: 'mappings' | 'candidates', params: URLSearchParams): KmExportParams =>
  scope === 'mappings' ? { scope, ...mappingFiltersFromUrl(params) } : { scope, ...candidateFiltersFromUrl(params) };

/** Detail page URL. `from` carries the dashboard's query string so Back restores the tab, filters and page. */
export function candidateDetailPath(candidateId: string, websiteId: string, auditId: string, from?: string): string {
  const p = new URLSearchParams({ websiteId, auditId });
  if (from) p.set('from', from);
  return `${KEYWORD_MAPPING_PATH}/candidates/${encodeURIComponent(candidateId)}?${p.toString()}`;
}

/** The dashboard of an audit run on a tab (website and audit kept). */
export const dashboardPath = (websiteId: string, auditId: string, tab: KmTabKey = 'overview'): string =>
  `${KEYWORD_MAPPING_PATH}?${new URLSearchParams({ websiteId, auditId, tab }).toString()}`;

/** Back link target; the path is ours and only the query string is taken from the URL. */
export function backToKeywordMappingPath(params: URLSearchParams): string {
  const from = params.get('from');
  if (from) return `${KEYWORD_MAPPING_PATH}?${from}`;
  const p = new URLSearchParams({ tab: 'cannibalization' });
  for (const k of ['websiteId', 'auditId']) {
    const v = params.get(k);
    if (v) p.set(k, v);
  }
  return `${KEYWORD_MAPPING_PATH}?${p.toString()}`;
}

/** There is no task-creation API, so Create Fix Task is a link into the existing Fix Center with this website and audit as context. */
export const fixTaskPath = (websiteId: string, auditId: string): string => fixCenterPath({ websiteId, auditId, source: 'keyword-mapping' });

/** Missing numbers read "Unavailable": the UI never estimates a metric. */
export const metricText = (n: number | null | undefined, suffix = ''): string => (n === null || n === undefined ? 'Unavailable' : `${n.toLocaleString()}${suffix}`);

export const percentText = (n: number | null | undefined): string => (n === null || n === undefined ? 'Unavailable' : `${Math.round(n * 10) / 10}%`);

/** Friendly text for a failed request. 401 is handled by the shared client. 409 on a save is a duplicate assignment. */
export function kmErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 400:
    case 422:
      return toErrorMessage(e);
    case 402:
      return 'Your plan does not allow this right now. Upgrade your plan to continue.';
    case 403:
      return 'You do not have permission to do this for this website.';
    case 404:
      return 'This audit, page or record could not be found. Refresh and try again.';
    case 409:
      return `This conflicts with an existing keyword assignment. ${toErrorMessage(e)}`.trim();
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    case 500:
      return 'Something went wrong on our side. Please try again.';
    default:
      return toErrorMessage(e);
  }
}

export type MappingField = 'pageUrl' | 'primaryKeyword' | 'secondaryKeywords' | 'intent' | 'notes';
export type MappingErrors = Partial<Record<MappingField, string>>;

const FIELDS: ReadonlyArray<MappingField> = ['pageUrl', 'primaryKeyword', 'secondaryKeywords', 'intent', 'notes'];

/** Backend validation messages (`errors: { field: [messages] }`) matched to the form fields; unknown keys are left for the form-level alert. */
export function fieldErrorsOf(e: unknown): MappingErrors {
  const errors = (e as { response?: { data?: { errors?: Record<string, string[]> } } })?.response?.data?.errors;
  const out: MappingErrors = {};
  if (!errors || typeof errors !== 'object') return out;
  for (const [key, messages] of Object.entries(errors)) {
    const field = FIELDS.find((f) => f.toLowerCase() === key.toLowerCase().replace(/^.*\./, ''));
    if (field && Array.isArray(messages) && messages.length > 0) out[field] = messages.join(' ');
  }
  return out;
}

/** Host of a URL without a leading "www.", or null when it is not a valid http(s) URL. */
function hostOf(url: string): string | null {
  try {
    const u = new URL(url);
    return u.protocol === 'http:' || u.protocol === 'https:' ? u.hostname.replace(/^www\./i, '').toLowerCase() : null;
  } catch {
    return null;
  }
}

/** Local checks only; duplicates and everything else the backend knows are reported by the backend. `websiteUrl` scopes the page URL. */
export function validateMapping(input: KmMappingInput, websiteUrl: string): MappingErrors {
  const errors: MappingErrors = {};
  const host = hostOf(input.pageUrl.trim());
  if (!input.pageUrl.trim()) errors.pageUrl = 'Enter the page URL.';
  else if (!host) errors.pageUrl = 'Enter a valid http(s) URL.';
  else if (host !== hostOf(websiteUrl)) errors.pageUrl = 'The page URL must belong to the selected website.';
  if (!input.primaryKeyword.trim()) errors.primaryKeyword = 'Select a primary keyword.';
  const secondary = input.secondaryKeywords.map((k) => k.trim().toLowerCase());
  if (input.primaryKeyword && secondary.includes(input.primaryKeyword.trim().toLowerCase())) errors.secondaryKeywords = 'A secondary keyword cannot repeat the primary keyword.';
  else if (new Set(secondary).size !== secondary.length) errors.secondaryKeywords = 'Each secondary keyword can be added once.';
  return errors;
}
