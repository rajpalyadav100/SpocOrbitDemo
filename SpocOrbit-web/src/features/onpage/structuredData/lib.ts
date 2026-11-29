import { toErrorMessage } from '../../../api/client';
import type { PagedResult } from '../../../types';
import type { SdAffected, SdExportParams, SdInsight, SdListParams, SdProcessingStatus, SdTabKey } from '../../../types/structuredData';
import { fixCenterPath } from '../../fixes/lib/routes';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import { STRUCTURED_DATA_PATH } from '../lib';

// FE-ON-009: pure helpers for the Structured Data pages. Paging, error, severity and badge helpers are shared with Metadata Analysis (`../metadata/lib`);
// the write-role check comes from Links & Images (`../linksImages/lib`). Nothing here validates or interprets markup: every status comes from the backend.

export const SD_TABS: ReadonlyArray<{ key: SdTabKey; label: string }> = [
  { key: 'issues', label: 'Issues' },
  { key: 'pages', label: 'Affected Pages' },
  { key: 'entities', label: 'Schema Entities' },
  { key: 'types', label: 'Schema Types' },
  { key: 'history', label: 'Validation History' },
];

export const isSdTab = (v: string | null): v is SdTabKey => SD_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab or the audit changes. */
export const SD_TAB_PARAM_KEYS = ['q', 'status', 'severity', 'rule', 'schemaType', 'format', 'parsing', 'validation', 'page', 'size'] as const;

export const ISSUE_STATUSES = ['Open', 'InReview', 'Accepted', 'Fixed', 'IgnoredThisRun', 'Ignored', 'Resolved'] as const; // GAP-18
export const SEVERITIES = ['Error', 'Warning', 'Info'] as const;
export const SOURCE_FORMATS = ['JsonLd', 'Microdata'] as const;
export const PARSING_STATUSES = ['Valid', 'Unsupported', 'Invalid', 'Failed'] as const;
export const VALIDATION_STATUSES = ['Valid', 'NotValidated', 'Warning', 'Invalid'] as const;

/** Rule codes the backend accepts are `SD-nnn`; the list is the catalogue shown in the filter (the summary does not list rules). */
export const SD_RULES = [
  { value: 'SD-001', label: 'SD-001' }, { value: 'SD-002', label: 'SD-002' }, { value: 'SD-003', label: 'SD-003' }, { value: 'SD-004', label: 'SD-004' },
  { value: 'SD-005', label: 'SD-005' }, { value: 'SD-006', label: 'SD-006' }, { value: 'SD-007', label: 'SD-007' }, { value: 'SD-008', label: 'SD-008' },
  { value: 'SD-009', label: 'SD-009' }, { value: 'SD-010', label: 'SD-010' },
] as const;

/**
 * Missing, unavailable and not-yet-processed values are different things, so each gets its own wording instead of a failure state.
 * Anything else is shown as the backend sent it.
 */
const LABELS: Readonly<Record<string, string>> = {
  JsonLd: 'JSON-LD',
  Microdata: 'Microdata',
  NotValidated: 'Not validated',
  NotEligible: 'Not eligible',
  NotEvaluated: 'Not yet processed',
  CompletedWithErrors: 'Completed with errors',
  Pending: 'Queued',
  Fixed: 'Fixed (unverified)', // GAP-18: a user's claim, not a verified result
  InReview: 'In Review',
  IgnoredThisRun: 'Ignored this run',
};
export const sdLabel = (v: string): string => LABELS[v] ?? v.replace(/([a-z])([A-Z0-9])/g, '$1 $2');

/** A URL value is used only when it is one of the allowed options; anything else is ignored. */
const oneOf = (v: string | null, allowed: ReadonlyArray<string>): string | undefined => allowed.find((a) => a === v);

export type SdFilters = Omit<SdListParams, 'pageNumber' | 'pageSize'>;

/** Filters held in the URL for a tab. Only the filters the tab's endpoint accepts are read; `schemaTypes` are the backend's own detected types. */
export function filtersFromUrl(tab: SdTabKey, params: URLSearchParams, schemaTypes: ReadonlyArray<string> = []): SdFilters {
  const search = params.get('q')?.trim() || undefined;
  const schemaType = oneOf(params.get('schemaType'), schemaTypes);
  switch (tab) {
    case 'issues':
      return { search, status: oneOf(params.get('status'), ISSUE_STATUSES), severity: oneOf(params.get('severity'), SEVERITIES), schemaType, ruleCode: oneOf(params.get('rule'), SD_RULES.map((r) => r.value)) };
    case 'pages':
      return { search, schemaType, parsingStatus: oneOf(params.get('parsing'), PARSING_STATUSES), validationStatus: oneOf(params.get('validation'), VALIDATION_STATUSES) };
    case 'entities':
      return {
        search, schemaType, format: oneOf(params.get('format'), SOURCE_FORMATS), parsingStatus: oneOf(params.get('parsing'), PARSING_STATUSES),
        validationStatus: oneOf(params.get('validation'), VALIDATION_STATUSES),
      };
    case 'types':
    case 'history':
      return { search };
  }
}

/** GAP-07: the active tab's export request, read from the URL the same way the table reads it. `null` when the tab has no export. */
export function exportParamsFromUrl(tab: SdTabKey, params: URLSearchParams, schemaTypes: ReadonlyArray<string> = []): SdExportParams | null {
  if (tab !== 'issues' && tab !== 'entities') return null;
  return { scope: tab, ...filtersFromUrl(tab, params, schemaTypes) };
}

/** GAP-07: friendly text for a failed CSV export. The response body is a blob, so only the status is mapped. */
export function sdExportErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return 'Your plan does not allow this export right now. Upgrade your plan to continue.';
    case 403:
      return 'You do not have access to export structured data results for this website.';
    case 404:
      return 'This audit could not be found. Refresh and try again.';
    case 409:
      return 'This audit has not been analyzed yet. Run the analysis, then export.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many export requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

/** Detail page URL. `from` carries the dashboard's query string so Back restores the tab, filters and page. */
function detailPath(path: string, websiteId: string, auditId: string, from?: string): string {
  const p = new URLSearchParams({ websiteId, auditId });
  if (from) p.set('from', from);
  return `${path}?${p.toString()}`;
}

export const issueDetailPath = (issueId: string, websiteId: string, auditId: string, from?: string): string =>
  detailPath(`${STRUCTURED_DATA_PATH}/issues/${encodeURIComponent(issueId)}`, websiteId, auditId, from);

export const entityDetailPath = (entityId: string, websiteId: string, auditId: string, from?: string): string =>
  detailPath(`${STRUCTURED_DATA_PATH}/entities/${encodeURIComponent(entityId)}`, websiteId, auditId, from);

/** The Entities tab filtered to one schema type (the Schema Types tab's "open entities" link). */
export const entitiesOfTypePath = (schemaType: string, websiteId: string, auditId: string): string =>
  `${STRUCTURED_DATA_PATH}?${new URLSearchParams({ websiteId, auditId, tab: 'entities', schemaType }).toString()}`;

/** The dashboard of an audit run (website and audit kept). */
export const dashboardPath = (websiteId: string, auditId: string): string =>
  `${STRUCTURED_DATA_PATH}?${new URLSearchParams({ websiteId, auditId }).toString()}`;

/** Back link target; the path is ours and only the query string is taken from the URL. */
export function backToStructuredDataPath(params: URLSearchParams, tab: SdTabKey = 'issues'): string {
  const from = params.get('from');
  if (from) return `${STRUCTURED_DATA_PATH}?${from}`;
  const p = new URLSearchParams({ tab });
  for (const k of ['websiteId', 'auditId']) {
    const v = params.get(k);
    if (v) p.set(k, v);
  }
  return `${STRUCTURED_DATA_PATH}?${p.toString()}`;
}

/** Fix Center with this website and audit as context; there is no task-creation API, so Create Fix Task is a link into the existing Fix Center. */
export const fixTaskPath = (websiteId: string, auditId: string): string => fixCenterPath({ websiteId, auditId, source: 'structured-data' });

/**
 * The issue's affected pages arrive as one array (not paged), so search and paging run on that array through the same table. This is the only place that does
 * so; every list endpoint is paged by the server.
 */
export function pageAffected(all: SdAffected[], p: SdListParams): PagedResult<SdAffected> {
  const q = p.search?.toLowerCase();
  const rows = all.filter((r) => !q || [r.url, r.property, r.message, r.evidence].some((t) => t?.toLowerCase().includes(q)));
  const start = (p.pageNumber - 1) * p.pageSize;
  return { items: rows.slice(start, start + p.pageSize), page: p.pageNumber, pageSize: p.pageSize, totalCount: rows.length, totalPages: Math.max(1, Math.ceil(rows.length / p.pageSize)) };
}

export const isRunning = (s: SdProcessingStatus | undefined): boolean => s === 'Pending' || s === 'Running';
export const isReady = (s: SdProcessingStatus | undefined): boolean => s === 'Completed' || s === 'CompletedWithErrors';

/** Banner text for a run result that needs the user's attention; null when the run finished normally. */
export function processingNotice(s: SdProcessingStatus | undefined, failedPages = 0): { kind: 'info' | 'error'; text: string } | null {
  switch (s) {
    case 'CompletedWithErrors':
      return { kind: 'info', text: `${failedPages ? `${failedPages.toLocaleString()} pages` : 'Some pages'} could not be fully processed, so these results are partial. Run the analysis again to retry.` };
    case 'Failed':
      return { kind: 'error', text: 'The last structured data analysis failed. Run the analysis again.' };
    case 'Skipped':
      return { kind: 'info', text: 'The last structured data analysis was skipped for this audit.' };
    default:
      return null;
  }
}

/** Share of a total as text, from two backend counts; null when it cannot be calculated. */
export const shareText = (count: number | null | undefined, total: number): string | null =>
  count == null || total <= 0 ? null : `${Math.round((count / total) * 1000) / 10}%`;

/** The backend's insight level is free text; it only picks the icon and colour. The sentence itself is the backend's. */
export function insightTone(level: string): 'success' | 'warning' | 'info' {
  const l = level.toLowerCase();
  if (/(success|good|ok|valid|positive)/.test(l)) return 'success';
  if (/(warn|error|critical|invalid|issue)/.test(l)) return 'warning';
  return 'info';
}

export const toInsights = (list: ReadonlyArray<SdInsight> | undefined): Array<{ tone: 'success' | 'warning' | 'info'; text: string }> =>
  (list ?? []).map((i) => ({ tone: insightTone(i.level), text: i.message }));
