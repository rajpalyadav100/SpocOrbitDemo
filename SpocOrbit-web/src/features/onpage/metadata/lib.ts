import { toErrorMessage } from '../../../api/client';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import type { MdAnalysisStatus, MdExportParams, MdListParams, MdPageStatus, MdSeverity } from '../../../types/metadataAnalysis';
import { METADATA_HEADINGS_PATH } from '../lib';
import { fixGroupPath, isRuleCode } from '../../fixes/lib/routes';

// DG-ON-005: pure helpers for the Metadata & Heading Analysis pages.

export const PAGE_SIZES = [10, 25, 50] as const;
export const DEFAULT_PAGE_SIZE = 10;

export type MdTab = 'pages' | 'metadata' | 'heading' | 'recommendations';

export const MD_TABS: ReadonlyArray<{ key: MdTab; label: string }> = [
  { key: 'pages', label: 'Pages' },
  { key: 'metadata', label: 'Metadata Issues' },
  { key: 'heading', label: 'Heading Issues' },
  { key: 'recommendations', label: 'Recommendations' },
];

export const isMdTab = (v: string | null): v is MdTab => MD_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab changes. `rule` is a rule code chosen in Metadata Issues by Type. */
export const MD_TAB_PARAM_KEYS = ['q', 'status', 'indexability', 'issueCategory', 'contentType', 'severity', 'category', 'rule', 'sort', 'page', 'size'] as const;

export const SEVERITIES = ['Error', 'Warning', 'Info'] as const;
/** GAP-24: the statuses a metadata issue can show (unified status, this audit's overlay, or Resolved when nothing is affected). */
export const ISSUE_STATUSES = ['Open', 'InReview', 'Accepted', 'Fixed', 'IgnoredThisRun', 'Ignored', 'Resolved'] as const;
export const PAGE_STATUSES: ReadonlyArray<MdPageStatus> = ['Analyzed', 'Failed', 'Skipped', 'Pending', 'NotExtracted'];
export const INDEXABILITY = ['Indexable', 'Noindex', 'Nofollow', 'Robots.txt blocked', 'Canonical conflict', 'Redirected', 'Other'] as const;
export const ISSUE_CATEGORIES = [{ value: 'Metadata', label: 'Metadata' }, { value: 'Heading', label: 'Heading' }, { value: 'None', label: 'No issues' }] as const;
/** The content-type filter is a prefix match on the page's content type. */
export const CONTENT_TYPES = [{ value: 'text/html', label: 'HTML' }, { value: 'application/pdf', label: 'PDF' }, { value: 'image/', label: 'Images' }] as const;
/** Rule categories of BE-ON-005, per tab (the summary does not list them). */
export const METADATA_CATEGORIES = ['Page Structure', 'Length Guidance', 'Technical Metadata', 'Social Metadata'] as const;
export const HEADING_CATEGORIES = ['Heading Structure'] as const;

/** Columns the backend can sort by, per tab. Recommendations are not sortable (the endpoint is not paged). */
const SORT_FIELDS: Readonly<Record<MdTab, ReadonlyArray<string>>> = {
  pages: ['url', 'title', 'canonical', 'indexability', 'issues', 'wordCount', 'lastCrawled', 'status'],
  metadata: ['ruleCode', 'severity', 'affectedPages', 'category', 'status'],
  heading: ['ruleCode', 'severity', 'affectedPages', 'category', 'status'],
  recommendations: [],
};

export function toMdSort(tab: MdTab, sort: string | undefined): { sortBy?: string; sortDirection?: 'asc' | 'desc' } {
  if (!sort) return {};
  const desc = sort.startsWith('-');
  const field = desc ? sort.slice(1) : sort;
  return SORT_FIELDS[tab].includes(field) ? { sortBy: field, sortDirection: desc ? 'desc' : 'asc' } : {};
}

export const pageNumberOf = (params: URLSearchParams): number => Math.max(1, Math.floor(Number(params.get('page'))) || 1);

export function pageSizeOf(params: URLSearchParams): number {
  const n = Number(params.get('size'));
  return (PAGE_SIZES as ReadonlyArray<number>).includes(n) ? n : DEFAULT_PAGE_SIZE;
}

/** A URL value is used only when it is one of the allowed options; anything else is ignored. */
const oneOf = (v: string | null, allowed: ReadonlyArray<string>): string | undefined => allowed.find((a) => a === v);

const RULE_CODE = /^(META|HEAD)-\d{3}$/i;

export type ListFilters = Omit<MdListParams, 'pageNumber' | 'pageSize'>;

/** Filters held in the URL for a tab. The same function feeds the table and the CSV export, so the export always matches the filters. */
export function filtersFromUrl(tab: MdTab, params: URLSearchParams): ListFilters {
  const q = params.get('q')?.trim() || undefined;
  const sort = toMdSort(tab, params.get('sort') ?? undefined);
  switch (tab) {
    case 'pages':
      return {
        search: q, status: oneOf(params.get('status'), PAGE_STATUSES), indexability: oneOf(params.get('indexability'), INDEXABILITY),
        issueCategory: oneOf(params.get('issueCategory'), ISSUE_CATEGORIES.map((c) => c.value)), contentType: oneOf(params.get('contentType'), CONTENT_TYPES.map((c) => c.value)), ...sort,
      };
    case 'metadata':
    case 'heading': {
      const rule = params.get('rule');
      return {
        search: q, issueType: tab === 'metadata' ? 'Metadata' : 'Heading', severity: oneOf(params.get('severity'), SEVERITIES),
        status: oneOf(params.get('status'), ISSUE_STATUSES), category: oneOf(params.get('category'), tab === 'metadata' ? METADATA_CATEGORIES : HEADING_CATEGORIES),
        ruleCode: rule && RULE_CODE.test(rule) ? rule.toUpperCase() : undefined, ...sort,
      };
    }
    case 'recommendations':
      return { search: q, severity: oneOf(params.get('severity'), SEVERITIES) };
  }
}

/** Export filters for a tab, or null when the backend cannot export it (Recommendations). Pages export `scope=pages`, issues `scope=issues`. */
export function exportParamsFromUrl(tab: MdTab, params: URLSearchParams): MdExportParams | null {
  if (tab === 'recommendations') return null;
  const f = filtersFromUrl(tab, params);
  return {
    scope: tab === 'pages' ? 'pages' : 'issues', search: f.search, status: f.status, indexability: f.indexability, issueCategory: f.issueCategory,
    contentType: f.contentType, severity: f.severity, category: f.category, issueType: f.issueType, ruleCode: f.ruleCode,
  };
}

/** Detail page URL. `from` carries the dashboard's query string so Back restores the tab, filters and page. */
export function issueDetailPath(issueId: string, websiteId: string, auditId: string, from?: string): string {
  const p = new URLSearchParams({ websiteId, auditId });
  if (from) p.set('from', from);
  return `${METADATA_HEADINGS_PATH}/issues/${encodeURIComponent(issueId)}?${p.toString()}`;
}

/** Back link target; the path is ours and only the query string is taken from the URL. */
export function backToIssuesPath(params: URLSearchParams): string {
  const from = params.get('from');
  if (from) return `${METADATA_HEADINGS_PATH}?${from}`;
  const p = new URLSearchParams({ tab: 'metadata' });
  for (const k of ['websiteId', 'auditId']) {
    const v = params.get(k);
    if (v) p.set(k, v);
  }
  return `${METADATA_HEADINGS_PATH}?${p.toString()}`;
}

export const isAnalyzing = (s: MdAnalysisStatus | undefined): boolean => s === 'Pending' || s === 'Running';

export const isReady = (s: MdAnalysisStatus | undefined): boolean => s === 'Completed' || s === 'CompletedWithErrors';

/** Backend `Pending` reads "Queued". */
export const analysisLabel = (s: string): string => (s === 'NotEvaluated' ? 'Not evaluated' : s === 'Pending' ? 'Queued' : s);

export const pageStatusLabel = (s: string): string => (s === 'NotExtracted' ? 'Not extracted' : s);

/** "MissingH1" -> "Missing H1", "SkippedHeadingLevel" -> "Skipped Heading Level". */
export const kindLabel = (kind: string): string => kind.replace(/([a-z])([A-Z0-9])/g, '$1 $2');

/** "Missing Title" -> "missing-title", so any backend label is a valid class modifier. */
export const slug = (v: string): string => v.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-|-$/g, '');

export const severityClass = (s: MdSeverity): string => `so-badge so-sev--${s.toLowerCase()}`;

/** Page numbers around the current page: [1, '…', 4, 5, 6, '…', 235]. */
export function pageWindow(page: number, last: number): Array<number | '…'> {
  if (last <= 5) return Array.from({ length: last }, (_, i) => i + 1);
  const set = new Set([1, 2, 3, page - 1, page, page + 1, last].filter((n) => n >= 1 && n <= last));
  const sorted = [...set].sort((a, b) => a - b);
  const out: Array<number | '…'> = [];
  sorted.forEach((n, i) => {
    if (i > 0 && n - sorted[i - 1] > 1) out.push('…');
    out.push(n);
  });
  return out;
}

/** Friendly text for a failed Run Analysis or export. 401 is handled by the shared client. */
export function mdErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return 'Your plan does not allow this right now. Upgrade your plan to continue.';
    case 403:
      return 'You do not have permission to do this for this website.';
    case 404:
      return 'This audit or issue could not be found. Refresh and try again.';
    case 409:
      return 'The audit is not completed or has no extracted page facts. Complete a crawl and page-facts extraction first.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

/** Hands a generated file to the browser. */
export function saveBlob(blob: Blob, filename: string): void {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

/** GAP-23: Fix Center's rule page (GAP-04 guidance), with the issue reference and audit context. Null when Fix Center cannot take the rule code. */
export function fixTaskPath(issue: { id: string; ruleCode: string }, websiteId: string, auditId: string): string | null {
  return isRuleCode(issue.ruleCode) ? fixGroupPath(issue.ruleCode, { websiteId, auditId, issueId: issue.id, source: 'metadata-headings' }) : null;
}
