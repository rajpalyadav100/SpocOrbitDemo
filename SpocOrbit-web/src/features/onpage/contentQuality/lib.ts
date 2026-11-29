import type { CqExportParams, CqListParams, CqSimilarityKind } from '../../../types/contentQuality';
import { CONTENT_QUALITY_PATH } from '../lib';
import { percentText } from '../pageFacts/lib';
import { fixGroupPath, isRuleCode } from '../../fixes/lib/routes';

// DG-ON-006: pure helpers for the Content Quality pages. Paging, error, severity and download helpers are shared with
// Metadata Analysis (`../metadata/lib`) and are not repeated here.

export type CqTab = 'issues' | 'pages' | 'similarity' | 'recommendations';

export const CQ_TABS: ReadonlyArray<{ key: CqTab; label: string }> = [
  { key: 'issues', label: 'Issues' },
  { key: 'pages', label: 'Pages' },
  { key: 'similarity', label: 'Similarity' },
  { key: 'recommendations', label: 'Recommendations' },
];

export const isCqTab = (v: string | null): v is CqTab => CQ_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab or the audit changes. */
export const CQ_TAB_PARAM_KEYS = ['q', 'status', 'severity', 'category', 'rule', 'pageType', 'issueState', 'kind', 'sort', 'page', 'size'] as const;

/** Issue statuses the tab can show and filter on (GAP-18 unified set, GAP-34 IgnoredThisRun for this audit); Resolved is set by the backend. */
export const ISSUE_STATUSES = ['Open', 'InReview', 'Accepted', 'Fixed', 'IgnoredThisRun', 'Ignored', 'Resolved'] as const; // GAP-18, GAP-34
export const PAGE_STATUSES = ['Analyzed', 'Failed', 'Skipped', 'Pending', 'NotExtracted', 'NeedsReextraction'] as const;
export const PAGE_TYPES = ['Article', 'Product', 'Landing', 'Service', 'Utility', 'General'] as const;
export const PAGE_ISSUE_OPTIONS = [{ value: 'WithIssues', label: 'With issues' }, { value: 'None', label: 'No issues' }] as const;
export const SIMILARITY_KINDS: ReadonlyArray<CqSimilarityKind> = ['Identical', 'Near'];

/**
 * A similarity candidate carries no issue id, so it opens the issue of the rule that produces its kind. The id is found in the issues list
 * by rule code (BE-ON-006: CONTENT-002 = near-similar, CONTENT-009 = identical main content).
 */
export const SIMILARITY_RULE: Readonly<Record<CqSimilarityKind, string>> = { Near: 'CONTENT-002', Identical: 'CONTENT-009' };

/** "NotExtracted" -> "Not Extracted", "NeedsImprovement" -> "Needs Improvement". */
export const spaced = (v: string): string => v.replace(/([a-z])([A-Z])/g, '$1 $2');

/** The backend scores similarity as a ratio (0-1); the UI shows it as a percentage. */
export const similarityText = (ratio: number): string => percentText(ratio * 100);

/** Columns the backend can sort by, per tab. */
const SORT_FIELDS: Readonly<Record<CqTab, ReadonlyArray<string>>> = {
  issues: ['ruleCode', 'severity', 'affectedPages', 'category', 'status'],
  pages: ['url', 'title', 'pageType', 'wordCount', 'score', 'issues', 'lastCrawled', 'status'],
  similarity: [],
  recommendations: [],
};

export function toCqSort(tab: CqTab, sort: string | undefined): { sortBy?: string; sortDirection?: 'asc' | 'desc' } {
  if (!sort) return {};
  const desc = sort.startsWith('-');
  const field = desc ? sort.slice(1) : sort;
  return SORT_FIELDS[tab].includes(field) ? { sortBy: field, sortDirection: desc ? 'desc' : 'asc' } : {};
}

/** A URL value is used only when it is one of the allowed options; anything else is ignored. */
const oneOf = (v: string | null, allowed: ReadonlyArray<string>): string | undefined => allowed.find((a) => a === v);

/** Category and rule options come from the summary, so the URL can only select values the backend listed. */
export interface CqAllowed {
  categories: ReadonlyArray<string>;
  rules: ReadonlyArray<string>;
}

export type CqFilters = Omit<CqListParams, 'pageNumber' | 'pageSize'>;

/** Filters held in the URL for a tab. The same function feeds the table and the CSV export, so the export always matches. */
export function filtersFromUrl(tab: CqTab, params: URLSearchParams, allowed: CqAllowed): CqFilters {
  const q = params.get('q')?.trim() || undefined;
  const sort = toCqSort(tab, params.get('sort') ?? undefined);
  switch (tab) {
    case 'issues':
      return {
        search: q, status: oneOf(params.get('status'), ISSUE_STATUSES), severity: oneOf(params.get('severity'), ['Error', 'Warning', 'Info']),
        category: oneOf(params.get('category'), allowed.categories), ruleCode: oneOf(params.get('rule'), allowed.rules), ...sort,
      };
    case 'pages':
      return {
        search: q, status: oneOf(params.get('status'), PAGE_STATUSES), pageType: oneOf(params.get('pageType'), PAGE_TYPES),
        issueState: oneOf(params.get('issueState'), PAGE_ISSUE_OPTIONS.map((o) => o.value)), ...sort,
      };
    case 'similarity':
      return { search: q, kind: oneOf(params.get('kind'), SIMILARITY_KINDS) };
    case 'recommendations':
      return { search: q, severity: oneOf(params.get('severity'), ['Error', 'Warning', 'Info']) };
  }
}

/** Export filters for a tab, or null when the backend cannot export it (the endpoint exports pages or issues only). */
export function exportParamsFromUrl(tab: CqTab, params: URLSearchParams, allowed: CqAllowed): CqExportParams | null {
  if (tab !== 'issues' && tab !== 'pages') return null;
  const { search, status, severity, category, ruleCode, pageType, issueState } = filtersFromUrl(tab, params, allowed);
  return { scope: tab, search, status, severity, category, ruleCode, pageType, issueState };
}

/** Detail page URL. `from` carries the dashboard's query string so Back restores the tab, filters and page. */
export function issueDetailPath(issueId: string, websiteId: string, auditId: string, from?: string): string {
  const p = new URLSearchParams({ websiteId, auditId });
  if (from) p.set('from', from);
  return `${CONTENT_QUALITY_PATH}/issues/${encodeURIComponent(issueId)}?${p.toString()}`;
}

/** Back link target; the path is ours and only the query string is taken from the URL. */
export function backToIssuesPath(params: URLSearchParams): string {
  const from = params.get('from');
  if (from) return `${CONTENT_QUALITY_PATH}?${from}`;
  const p = new URLSearchParams({ tab: 'issues' });
  for (const k of ['websiteId', 'auditId']) {
    const v = params.get(k);
    if (v) p.set(k, v);
  }
  return `${CONTENT_QUALITY_PATH}?${p.toString()}`;
}

/** GAP-23: Fix Center's rule page (GAP-04 guidance), with the issue reference and audit context. Null when Fix Center cannot take the rule code. */
export function fixTaskPath(issue: { id: string; ruleCode: string }, websiteId: string, auditId: string): string | null {
  return isRuleCode(issue.ruleCode) ? fixGroupPath(issue.ruleCode, { websiteId, auditId, issueId: issue.id, source: 'content-quality' }) : null;
}
