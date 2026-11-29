import { toErrorMessage } from '../../../api/client';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import type { PagedResult } from '../../../types';
import type { SmAffected, SmComparison, SmExportParams, SmListParams, SmProcessingStatus, SmSitemap, SmSummary, SmTabKey } from '../../../types/sitemap';
import { fixCenterPath } from '../../fixes/lib/routes';
import { SITEMAPS_PATH, formatNumber } from '../lib';

// FE-ON-008: pure helpers for the Sitemap pages. Paging, error, severity and badge helpers are shared with Metadata Analysis (`../metadata/lib`);
// the write-role check comes from Links & Images (`../linksImages/lib`).

export const SM_TABS: ReadonlyArray<{ key: SmTabKey; label: string }> = [
  { key: 'sitemaps', label: 'Sitemaps' },
  { key: 'urls', label: 'Sitemap URLs' },
  { key: 'issues', label: 'Issues' },
  { key: 'indexability', label: 'Indexability' },
];

export const isSmTab = (v: string | null): v is SmTabKey => SM_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab or the audit changes. `sitemap` (the chosen file of the URL tabs) is kept across tabs. */
export const SM_TAB_PARAM_KEYS = ['q', 'status', 'severity', 'rule', 'indexability', 'canonical', 'discovery', 'type', 'crawl', 'page', 'size'] as const;

export const SITEMAP_STATUSES = ['Valid', 'Warning', 'Invalid', 'Failed'] as const;
export const URL_STATUSES = ['Valid', 'Warning', 'Invalid'] as const;
export const INDEXABILITY_VALUES = ['Indexable', 'Noindex', 'Unknown'] as const;
export const CANONICAL_VALUES = ['Match', 'Conflict', 'Unavailable'] as const;
export const SITEMAP_TYPES = ['Sitemap', 'SitemapIndex'] as const;
export const DISCOVERY_SOURCES = ['RobotsTxt', 'CommonLocation', 'SitemapIndex', 'Manual'] as const;
export const SEVERITIES = ['Error', 'Warning', 'Info'] as const;
/** "Crawl discovery" filter: the backend's `foundInCrawl` flag. */
export const CRAWL_OPTIONS = [{ value: 'true', label: 'Found in crawl' }, { value: 'false', label: 'Not found in crawl' }] as const;

/** The rule catalogue of BE-ON-008 (catalog 1.0.0; the summary does not list rules). */
export const SM_RULES = [
  { value: 'SM-001', label: 'SM-001 — Invalid Sitemap XML' }, { value: 'SM-002', label: 'SM-002 — Invalid URL Format' },
  { value: 'SM-003', label: 'SM-003 — URL Canonical Conflict' }, { value: 'SM-004', label: 'SM-004 — Not Found (4xx)' },
  { value: 'SM-005', label: 'SM-005 — Redirecting URL (3xx)' }, { value: 'SM-006', label: 'SM-006 — Server Error (5xx)' },
  { value: 'SM-007', label: 'SM-007 — Sitemap URL Not Crawled' }, { value: 'SM-008', label: 'SM-008 — Sitemap and Robots Conflict' },
  { value: 'SM-009', label: 'SM-009 — Invalid Sitemap Reference' }, { value: 'SM-010', label: 'SM-010 — Duplicate Sitemap URL' },
  { value: 'SM-011', label: 'SM-011 — Invalid Sitemap Metadata' },
] as const;

/** A URL value is used only when it is one of the allowed options; anything else is ignored. */
const oneOf = (v: string | null, allowed: ReadonlyArray<string>): string | undefined => allowed.find((a) => a === v);
const values = (o: ReadonlyArray<{ value: string }>) => o.map((x) => x.value);

export type SmFilters = Omit<SmListParams, 'pageNumber' | 'pageSize'>;

/** Filters held in the URL for a tab. Only the filters the tab's endpoint accepts are read. */
export function filtersFromUrl(tab: SmTabKey, params: URLSearchParams): SmFilters {
  const search = params.get('q')?.trim() || undefined;
  switch (tab) {
    case 'sitemaps':
      return { search, status: oneOf(params.get('status'), SITEMAP_STATUSES), type: oneOf(params.get('type'), SITEMAP_TYPES), discovery: oneOf(params.get('discovery'), DISCOVERY_SOURCES) };
    case 'urls':
      return { search, status: oneOf(params.get('status'), URL_STATUSES), indexability: oneOf(params.get('indexability'), INDEXABILITY_VALUES), canonicalStatus: oneOf(params.get('canonical'), CANONICAL_VALUES) };
    case 'issues':
      return { search, severity: oneOf(params.get('severity'), SEVERITIES), ruleCode: oneOf(params.get('rule'), values(SM_RULES)) };
    case 'indexability':
      return {
        search, indexability: oneOf(params.get('indexability'), INDEXABILITY_VALUES), canonicalStatus: oneOf(params.get('canonical'), CANONICAL_VALUES),
        foundInCrawl: oneOf(params.get('crawl'), values(CRAWL_OPTIONS)),
      };
  }
}

/** The file whose URLs the URL tabs show: the URL's choice if it still exists, else the first URL set that has URLs, else the first file. */
export function chosenSitemap(list: ReadonlyArray<SmSitemap>, id: string | null): SmSitemap | undefined {
  return list.find((s) => s.id.toLowerCase() === id?.toLowerCase()) ?? list.find((s) => s.sitemapType === 'Sitemap' && s.urlCount > 0) ?? list[0];
}

export const EXPORT_UNAVAILABLE_TEXT = 'Export is available for Sitemap URLs, Issues and Indexability';

/**
 * GAP-06: the active tab's export request, read from the URL the same way the table reads it. The URL tabs export the file they show.
 * `null` when the tab has no export (Sitemaps) or there is no file.
 */
export function exportParamsFromUrl(tab: SmTabKey, params: URLSearchParams, sitemaps: ReadonlyArray<SmSitemap>): SmExportParams | null {
  if (tab === 'issues') return { scope: 'issues', ...filtersFromUrl(tab, params) };
  if (tab === 'sitemaps') return null;
  const chosen = chosenSitemap(sitemaps, params.get('sitemap'));
  return chosen ? { scope: 'urls', sitemapId: chosen.id, ...filtersFromUrl(tab, params) } : null;
}

/** GAP-06: friendly text for a failed CSV export. The response body is a blob, so only the status is mapped. */
export function sitemapExportErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return 'Your plan does not allow this export right now. Upgrade your plan to continue.';
    case 403:
      return 'You do not have access to export sitemap results for this website.';
    case 404:
      return 'This audit or sitemap file could not be found. Refresh and try again.';
    case 409:
      return 'The sitemaps have not been validated for this audit yet. Run the analysis, then export.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many export requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

/** The primary sitemap:the first top-level file listed in robots.txt, else the first top-level file. */
export function primarySitemap(list: ReadonlyArray<SmSitemap>): SmSitemap | undefined {
  const top = list.filter((s) => !s.parentSitemapId);
  return top.find((s) => s.discoverySource === 'RobotsTxt') ?? top[0];
}

/** Detail page URL. `from` carries the dashboard's query string so Back restores the tab, filters and page. */
function detailPath(path: string, websiteId: string, auditId: string, from?: string): string {
  const p = new URLSearchParams({ websiteId, auditId });
  if (from) p.set('from', from);
  return `${path}?${p.toString()}`;
}

export const sitemapDetailPath = (sitemapId: string, websiteId: string, auditId: string, from?: string): string =>
  detailPath(`${SITEMAPS_PATH}/${encodeURIComponent(sitemapId)}`, websiteId, auditId, from);

export const issueDetailPath = (issueId: string, websiteId: string, auditId: string, from?: string): string =>
  detailPath(`${SITEMAPS_PATH}/issues/${encodeURIComponent(issueId)}`, websiteId, auditId, from);

/** Back link target; the path is ours and only the query string is taken from the URL. */
export function backToSitemapsPath(params: URLSearchParams, tab: SmTabKey = 'sitemaps'): string {
  const from = params.get('from');
  if (from) return `${SITEMAPS_PATH}?${from}`;
  const p = new URLSearchParams({ tab });
  for (const k of ['websiteId', 'auditId']) {
    const v = params.get(k);
    if (v) p.set(k, v);
  }
  return `${SITEMAPS_PATH}?${p.toString()}`;
}

/** Fix Center with this website and audit as context; the backend has no issue-level task API, so Create Fix Task is a link into the existing Fix Center. */
export const fixTaskPath = (websiteId: string, auditId: string): string => fixCenterPath({ websiteId, auditId, source: 'sitemaps' });

/**
 * The issue's affected URLs arrive as one array (not paged), so search and paging run on that array through the same table. This is the only place that does so;
 * every list endpoint is paged by the server.
 */
export function pageAffected(all: SmAffected[], p: SmListParams): PagedResult<SmAffected> {
  const q = p.search?.toLowerCase();
  const rows = all.filter((r) => !q || [r.url, r.sitemapUrl, r.evidence].some((t) => t.toLowerCase().includes(q)));
  const start = (p.pageNumber - 1) * p.pageSize;
  return { items: rows.slice(start, start + p.pageSize), page: p.pageNumber, pageSize: p.pageSize, totalCount: rows.length, totalPages: Math.max(1, Math.ceil(rows.length / p.pageSize)) };
}

/**
 * Missing, unavailable and not-yet-processed values are different things, so each gets its own wording instead of a failure state.
 * Anything else is shown as the backend sent it.
 */
const STATE_TEXT: Readonly<Record<string, string>> = {
  Unavailable: 'Unavailable',
  NotEvaluated: 'Not yet processed',
  Unknown: 'Unknown',
  SitemapIndex: 'Sitemap Index',
  RobotsTxt: 'robots.txt',
  CommonLocation: 'Common location',
  CompletedWithErrors: 'Completed with errors',
  Pending: 'Queued',
};
export const stateLabel = (v: string): string => STATE_TEXT[v] ?? v.replace(/([a-z])([A-Z0-9])/g, '$1 $2');

export const isRunning = (s: SmProcessingStatus | undefined): boolean => s === 'Pending' || s === 'Running';
export const isReady = (s: SmProcessingStatus | undefined): boolean => s === 'Completed' || s === 'CompletedWithErrors';

/** Banner text for a run result that needs the user's attention; null when the run finished normally. */
export function processingNotice(s: SmProcessingStatus | undefined, failedRules: string[] = []): { kind: 'info' | 'error'; text: string } | null {
  switch (s) {
    case 'CompletedWithErrors':
      return { kind: 'info', text: `Some sitemaps or rules could not be fully processed${failedRules.length ? ` (${failedRules.join(', ')})` : ''}, so these results are partial. Run the analysis again to retry.` };
    case 'Failed':
      return { kind: 'error', text: 'The last sitemap validation failed. Run the analysis again.' };
    case 'Skipped':
      return { kind: 'info', text: 'The last sitemap validation was skipped for this audit.' };
    default:
      return null;
  }
}

/** Share of a total as text, from two backend counts; null when it cannot be calculated. */
export const shareText = (count: number | null | undefined, total: number): string | null =>
  count == null || total <= 0 ? null : `${Math.round((count / total) * 1000) / 10}%`;

/**
 * The backend sends no insight sentences, so each one is a sentence over the backend's own counts (nothing is read from page data). A sentence is left out
 * when its count is unavailable, never reported as zero.
 */
export function buildInsights(s: SmSummary, c: SmComparison | null): Array<{ tone: 'success' | 'warning' | 'info'; text: string }> {
  const out: Array<{ tone: 'success' | 'warning' | 'info'; text: string }> = [];
  if (s.processingStatus === 'Completed') out.push({ tone: 'success', text: 'Sitemaps were discovered and validated successfully.' });
  if (s.errorUrls + s.warningUrls > 0) out.push({ tone: 'warning', text: `${formatNumber(s.errorUrls + s.warningUrls)} URL issues found (${formatNumber(s.warningUrls)} warnings, ${formatNumber(s.errorUrls)} errors).` });
  if (s.sitemapOnlyCount) out.push({ tone: 'info', text: `${formatNumber(s.sitemapOnlyCount)} URLs are in the sitemap but were not discovered in the crawl.` });
  if (s.crawlOnlyCount) out.push({ tone: 'info', text: `${formatNumber(s.crawlOnlyCount)} URLs were crawled but are not listed in the sitemap.` });
  if (c?.canonicalConflicts) out.push({ tone: 'warning', text: `${formatNumber(c.canonicalConflicts)} sitemap URLs conflict with their canonical URL.` });
  if (c?.noindexUrls) out.push({ tone: 'warning', text: `${formatNumber(c.noindexUrls)} sitemap URLs are marked noindex.` });
  return out;
}

/**
 * Design gap 7: file name for a downloaded sitemap source: the URL's last path segment (".xml" added when missing), "-partial" before the
 * extension when the stored text is cut. Characters that are not safe in a file name become "_".
 */
export function sourceFileName(sitemapUrl: string, truncated: boolean): string {
  let name = 'sitemap.xml';
  try {
    const last = new URL(sitemapUrl).pathname.split('/').filter(Boolean).pop();
    if (last) name = last;
  } catch {
    // keep the default name
  }
  name = name.replace(/[^A-Za-z0-9._-]/g, '_');
  if (!/\.xml$/i.test(name)) name += '.xml';
  return truncated ? name.replace(/\.xml$/i, '-partial.xml') : name;
}
