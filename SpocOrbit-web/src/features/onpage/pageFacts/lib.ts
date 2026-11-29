import { toErrorMessage } from '../../../api/client';
import { httpStatusOf, retryAfterSeconds } from '../../verification/lib';
import type { CrawlHistoryItem } from '../../../types/crawl';
import type { CountPercent, ExtractionRunStatus, ExtractionStatus, PageFactSortField } from '../../../types/pageFacts';
import { PAGE_FACTS_PATH, formatDateTime } from '../lib';

// DG-ON-003: pure helpers for the Page Facts page.

export const PAGE_SIZE = 10;

export type FactsTab = 'pages' | 'headings' | 'images' | 'links' | 'structuredData' | 'response';

export const FACTS_TABS: ReadonlyArray<{ key: FactsTab; label: string }> = [
  { key: 'pages', label: 'Pages' },
  { key: 'headings', label: 'Headings' },
  { key: 'images', label: 'Images' },
  { key: 'links', label: 'Links' },
  { key: 'structuredData', label: 'Structured Data' },
  { key: 'response', label: 'Response' },
];

export const isFactsTab = (v: string | null): v is FactsTab => FACTS_TABS.some((t) => t.key === v);

/** Query keys owned by a tab; cleared when the tab changes. */
export const TAB_PARAM_KEYS = ['q', 'status', 'type', 'issues', 'sort', 'page'] as const;

/** Detail page URL; carries the website and audit so the way back keeps the context. */
export function pageDetailPath(crawlPageId: string, websiteId: string, auditId: string): string {
  return `${PAGE_FACTS_PATH}/${crawlPageId}?websiteId=${encodeURIComponent(websiteId)}&auditId=${encodeURIComponent(auditId)}`;
}

export function pageFactsPath(websiteId: string | undefined, auditId: string | undefined, tab?: FactsTab): string {
  const p = new URLSearchParams();
  if (websiteId) p.set('websiteId', websiteId);
  if (auditId) p.set('auditId', auditId);
  if (tab) p.set('tab', tab);
  const qs = p.toString();
  return qs ? `${PAGE_FACTS_PATH}?${qs}` : PAGE_FACTS_PATH;
}

const ymdOf = (iso: string): string => {
  const d = new Date(iso);
  return `${d.getUTCFullYear()}${String(d.getUTCMonth() + 1).padStart(2, '0')}${String(d.getUTCDate()).padStart(2, '0')}`;
};

/**
 * "AUD-20261112-001 (12 Nov 2026, 09:24)". Design gap 2: the number is the backend's `auditCode` (request date plus the run's order among
 * that website's runs of the same UTC day, oldest = 001). An older backend sends none; the same number is then worked out from `all`.
 */
export function auditLabel(run: Pick<CrawlHistoryItem, 'jobId' | 'requestedAt' | 'auditCode'>, all: ReadonlyArray<Pick<CrawlHistoryItem, 'jobId' | 'requestedAt'>>): string {
  if (run.auditCode) return `${run.auditCode} (${formatDateTime(run.requestedAt)})`;
  const ymd = ymdOf(run.requestedAt);
  const sameDay = all.filter((r) => ymdOf(r.requestedAt) === ymd).sort((a, b) => a.requestedAt.localeCompare(b.requestedAt));
  const seq = String(Math.max(0, sameDay.findIndex((r) => r.jobId === run.jobId)) + 1).padStart(3, '0');
  return `AUD-${ymd}-${seq} (${formatDateTime(run.requestedAt)})`;
}

export const isRunActive = (s: ExtractionRunStatus | undefined): boolean => s === 'InProgress';

export const runStatusLabel = (s: ExtractionRunStatus | 'Queued' | 'NothingToExtract'): string =>
  s === 'NotStarted' ? 'Not started' : s === 'InProgress' ? 'In progress' : s === 'NothingToExtract' ? 'Nothing to extract' : s;

export const EXTRACTION_STATUSES: ExtractionStatus[] = ['Completed', 'Failed', 'Pending', 'Skipped'];

/** "97.4%"; a whole 100 reads "100%" as in the design. */
export const percentText = (p: number): string => (p === 100 ? '100%' : `${p.toFixed(1)}%`);

/** "2,287 (97.4%)" - the backend's count and percentage. */
export const countWithPercent = (c: CountPercent | null | undefined): string | null =>
  c ? `${c.count.toLocaleString()} (${percentText(c.percentage)})` : null;

/** Status chip wording: a Completed page reads "Extracted" as in the design; the filter still uses the backend value. */
export const statusLabel = (s: ExtractionStatus): string => (s === 'Completed' ? 'Extracted' : s);

/** Pages-table sort columns the backend accepts, keyed by the UI column. Meta description is not sortable. */
export const SORT_FIELDS: Readonly<Record<string, PageFactSortField>> = {
  url: 'url', title: 'title', h1Count: 'h1Count', wordCount: 'wordCount', imageCount: 'imageCount',
};

/** URL `sort` (`field` / `-field`) -> API sortBy + sortDirection. Unknown fields are ignored. */
export function toApiSort(sort: string | undefined): { sortBy?: PageFactSortField; sortDirection?: 'asc' | 'desc' } {
  if (!sort) return {};
  const desc = sort.startsWith('-');
  const sortBy = SORT_FIELDS[desc ? sort.slice(1) : sort];
  return sortBy ? { sortBy, sortDirection: desc ? 'desc' : 'asc' } : {};
}

/** Only http(s) URLs are made clickable or loaded as previews. */
export function safeHttpUrl(url: string | null | undefined): string | null {
  if (!url) return null;
  try {
    const u = new URL(url);
    return u.protocol === 'http:' || u.protocol === 'https:' ? u.toString() : null;
  } catch {
    return null;
  }
}

/** Friendly text for a failed Start Extraction. 402/409/429 are mapped; everything else uses the shared message. */
export function extractionErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return 'Your plan does not allow another extraction right now. Upgrade your plan to continue.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many extraction requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

/** Sort state of a column from a `field` / `-field` sort string, for `aria-sort`. */
export function sortDirection(sort: string | undefined, key: string): 'ascending' | 'descending' | 'none' {
  if (sort === key) return 'ascending';
  if (sort === `-${key}`) return 'descending';
  return 'none';
}

/** Click on a header: none -> ascending -> descending -> ascending. */
export const nextSort = (sort: string | undefined, key: string): string => (sort === key ? `-${key}` : key);
