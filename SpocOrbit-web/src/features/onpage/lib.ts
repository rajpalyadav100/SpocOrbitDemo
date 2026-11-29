import { toErrorMessage } from '../../api/client';
import { httpStatusOf, retryAfterSeconds } from '../verification/lib';
import { accessibilityPath } from '../accessibility/lib/filters';
import { problemsPath } from '../problems/lib/problemSearch';
import type { CrawlCounts, CrawlIndexabilityCount, CrawlJobStatus, CrawlSources, PostCrawlModuleStatus, PostCrawlRunStatus } from '../../types/crawl';
import type { TechnicalSummary } from '../../types/technicalSeo';
import { Globe, Search, Accessibility, TriangleAlert, FileText, type IconComponent } from '../../components/icons';

// DG-ON-001-FE: pure helpers for the On-Page SEO module.

export const ONPAGE_PATH = '/on-page-seo';
export const CRAWL_HISTORY_PATH = '/on-page-seo/crawl-history';
export const CRAWL_DISCOVERY_PATH = '/on-page-seo/crawl-discovery';
export const PAGE_FACTS_PATH = '/on-page-seo/page-facts';
export const TECHNICAL_SEO_PATH = '/on-page-seo/technical-seo';
export const METADATA_HEADINGS_PATH = '/on-page-seo/metadata-headings';
export const CONTENT_QUALITY_PATH = '/on-page-seo/content-quality';
export const LINKS_IMAGES_PATH = '/on-page-seo/links-images';
export const SITEMAPS_PATH = '/on-page-seo/sitemaps';
export const STRUCTURED_DATA_PATH = '/on-page-seo/structured-data';
export const KEYWORD_MAPPING_PATH = '/on-page-seo/keyword-mapping';
export const RECOMMENDATIONS_PATH = '/on-page-seo/recommendations';
export const PERFORMANCE_PATH = '/on-page-seo/performance';
// DG-ON-013
export const AUDIT_MONITORING_PATH = '/on-page-seo/audit-monitoring';
export const AUDIT_HISTORY_PATH = '/on-page-seo/audit-history';
export const ISSUE_LIFECYCLE_PATH = '/on-page-seo/issues/lifecycle';
export const AUDIT_SCHEDULES_PATH = '/on-page-seo/audit-schedules';
export const AUDIT_NOTIFICATIONS_PATH = '/on-page-seo/audit-notifications';
export const AUDIT_RETENTION_PATH = '/on-page-seo/audit-retention';
// DG-ON-014
export const ONPAGE_REPORTS_PATH = '/on-page-seo/reports';
// DG-ON-014 Flow 2
export const ONPAGE_EXPORTS_PATH = '/on-page-seo/reports/exports';

// DG-ON-015
export const ONPAGE_CMS_PATH = '/on-page-seo/cms';

// DG-ON-016
export const ONPAGE_SETTINGS_PATH = '/on-page-seo/settings';

/** Appends `?websiteId=` when a website is selected. */
export const withWebsite = (path: string, websiteId?: string): string =>
  websiteId ? `${path}?websiteId=${encodeURIComponent(websiteId)}` : path;

/** Where each sub-nav link goes. Only some existing pages can take the website; the rest ignore it. */
export function moduleLinks(websiteId?: string) {
  return [
    { label: 'Websites', to: '/websites', icon: Globe },
    // /seo does not read ?websiteId yet (existing page is out of scope); the param is kept for when it does.
    { label: 'SEO Issues', to: withWebsite('/seo', websiteId), icon: Search },
    { label: 'Accessibility', to: websiteId ? accessibilityPath(websiteId) : '/accessibility', icon: Accessibility },
    { label: 'Problems', to: websiteId ? problemsPath({ websiteId: [websiteId] }) : '/problems', icon: TriangleAlert },
    // DG-ON-014: "Reports" in this bar is now the On-Page SEO reports tab; the weekly summaries keep their own page.
    // GAP-09: /reports preselects ?websiteId.
    { label: 'Weekly Reports', to: withWebsite('/reports', websiteId), icon: FileText },
  ] satisfies Array<{ label: string; to: string; icon: IconComponent }>;
}

/** Backend `Pending` is shown as "Queued". */
export const crawlStatusLabel = (status: CrawlJobStatus): string => (status === 'Pending' ? 'Queued' : status);

export const isActiveCrawl = (status: CrawlJobStatus | undefined): boolean => status === 'Pending' || status === 'Running';

/** GAP-08: wording for a post-crawl analysis status. */
const POST_CRAWL_STATUS_LABELS: Record<string, string> = { Pending: 'Queued', NotSelected: 'Not selected' };
export const postCrawlStatusLabel = (status: PostCrawlModuleStatus): string => POST_CRAWL_STATUS_LABELS[status] ?? status;

/** GAP-08: wording for the post-crawl run as a whole. */
const POST_CRAWL_RUN_LABELS: Record<string, string> = { Pending: 'Queued', CompletedWithErrors: 'Completed with errors' };
export const postCrawlRunLabel = (status: PostCrawlRunStatus): string => POST_CRAWL_RUN_LABELS[status] ?? status;

/** GAP-08: the post-crawl run is still working, so the panel keeps polling. */
export const isActivePostCrawlRun = (status: PostCrawlRunStatus | null | undefined): boolean => status === 'Pending' || status === 'Running';

export const formatDateTime = (iso: string | null | undefined): string => {
  if (!iso) return '—';
  return new Date(iso).toLocaleString('en-GB', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false });
};

/** "12 Nov 2026 at 09:24" (24-hour). */
export const formatDateTimeLong = (iso: string | null | undefined): string => {
  if (!iso) return '—';
  const d = new Date(iso);
  const date = d.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
  const time = d.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit', hour12: false });
  return `${date} at ${time}`;
};

/** Path (and query) of a crawled URL, e.g. "https://x.com/products" -> "/products". Falls back to the raw value. */
export function pagePath(url: string): string {
  try {
    const u = new URL(url);
    return `${u.pathname}${u.search}` || '/';
  } catch {
    return url;
  }
}

export const formatNumber = (n: number): string => n.toLocaleString();

/** The API omits null fields (WhenWritingNull), so a "null" value can arrive as undefined. */
export const formatPercent = (n: number | null | undefined): string => (n == null ? '—' : `${n.toFixed(1)}%`);

/** Display names (the approved design's wording). The API sends rule codes only. */
const RULE_NAMES: Record<string, string> = {
  SEO_TITLE_MISSING: 'Missing title',
  SEO_TITLE_DUPLICATE: 'Duplicate title',
  SEO_TITLE_LONG: 'Title too long (> 60 characters)',
  SEO_TITLE_SHORT: 'Title too short',
  SEO_META_DESC_MISSING: 'Missing meta description',
  SEO_META_DESC_LENGTH: 'Meta description length',
  SEO_IMG_ALT: 'Images without alt text',
  SEO_IMG_ALT_MISSING: 'Images without alt text',
  SEO_H1_MISSING: 'Missing H1 heading',
  SEO_H1_MULTIPLE: 'Multiple H1 headings',
  SEO_CANONICAL_MISSING: 'Missing canonical URL',
  SEO_CANONICAL_MISMATCH: 'Canonical URL mismatch',
  SEO_BROKEN_PAGE: 'Broken page',
  SEO_MIXED_CONTENT: 'Mixed content',
  SEO_NOINDEX: 'Page set to noindex',
  SEO_NOT_HTTPS: 'Page not served over HTTPS',
  SEO_NO_INTERNAL_LINKS: 'No internal links',
  SEO_REDIRECT: 'Redirect',
  SEO_SITEMAP_MISSING: 'Missing sitemap',
  SEO_STRUCTURED_DATA_INVALID: 'Invalid structured data',
  SEO_STRUCTURED_DATA_MISSING: 'Missing structured data',
  // GAP-05: one owner per check. Crawl-time findings are now stored under the owner code, so the owner codes need the same names.
  'META-001': 'Missing title',
  'META-002': 'Duplicate title',
  'META-003': 'Missing meta description',
  'HEAD-001': 'Missing H1 heading',
  'HEAD-002': 'Multiple H1 headings',
  'IMG-001': 'Images without alt text',
  'LINK-001': 'Broken internal link',
  'LINK-005': 'Redirect chain',
  'TECH-004': 'Page set to noindex',
  'TECH-005': 'Canonical issue',
  // GAP-08: hreflang, and the new owners of the crawl-time HTTPS checks.
  'TECH-011': 'Hreflang issue',
  'TECH-012': 'Page not served over HTTPS',
  'TECH-013': 'Mixed content',
  // GAP-35: click depth.
  'TECH-014': 'Page too deep',
};

/** Friendly rule name; unknown codes fall back to "SEO_FOO_BAR" -> "Foo bar". */
export function humanizeRuleCode(ruleCode: string): string {
  if (RULE_NAMES[ruleCode]) return RULE_NAMES[ruleCode];
  const words = ruleCode.replace(/^SEO_/, '').split('_').filter(Boolean).join(' ').toLowerCase();
  return words ? words.charAt(0).toUpperCase() + words.slice(1) : ruleCode;
}

// ---- DG-ON-002: Crawl & Discovery helpers ----

/** "00:12:36" between two server timestamps. `endIso` null means "still running": measured to `nowMs`. */
export function formatElapsed(startIso: string | null | undefined, endIso: string | null | undefined, nowMs: number): string {
  if (!startIso) return '—';
  const end = endIso ? new Date(endIso).getTime() : nowMs;
  const secs = Math.max(0, Math.floor((end - new Date(startIso).getTime()) / 1000));
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${pad(Math.floor(secs / 3600))}:${pad(Math.floor((secs % 3600) / 60))}:${pad(secs % 60)}`;
}

/** Share of a total, as shown beside a count. The counts themselves come from the backend. */
export const percentOf = (count: number, total: number): string => (total > 0 ? `${((count / total) * 100).toFixed(1)}%` : '0.0%');

/** Round a chart maximum up to a readable axis value (2,864 -> 3,000). */
export function niceCeil(n: number): number {
  if (!(n > 0)) return 1;
  const p = 10 ** Math.floor(Math.log10(n));
  return Math.ceil(n / p) * p;
}

/** "09:24" axis label for a chart point. */
export const formatShortTime = (iso: string): string =>
  new Date(iso).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit', hour12: false });

export const formatShortDate = (iso: string): string => new Date(iso).toLocaleDateString('en-GB', { day: '2-digit', month: 'short' });

/** The history API pages by count only (pageSize 1-100), so the trend offers audit-count periods only. */
export const TREND_PERIODS: ReadonlyArray<{ value: number; label: string }> = [
  { value: 6, label: 'Last 6 Audits' },
  { value: 10, label: 'Last 10 Audits' },
  { value: 30, label: 'Last 30 Audits' },
];

/** Backend stores seconds / bytes; the UI shows minutes / MB. */
export const secondsToMinutes = (s: number): number => Math.round((s / 60) * 100) / 100;
export const bytesToMb = (b: number): number => Math.round((b / (1024 * 1024)) * 100) / 100;

export interface UrlStatusRow {
  status: 'Fetched' | 'Queued' | 'Skipped' | 'Failed' | 'Other';
  label: string;
  count: number;
}

/**
 * URL status rows from the job counts. "Other" is only the part of `discovered` the four named counts do not explain;
 * FE-CRAWL-LIMIT-001: it is shown for older payloads only. When the backend sends the detailed breakdown, nothing is derived.
 */
export function urlStatusRows(c: CrawlCounts): UrlStatusRow[] {
  const rows: UrlStatusRow[] = [
    { status: 'Fetched', label: 'Fetched', count: c.crawled },
    { status: 'Queued', label: 'Queued', count: c.queued },
    { status: 'Skipped', label: 'Skipped', count: c.skipped },
    { status: 'Failed', label: 'Failed', count: c.failed },
  ];
  if (hasDetailedBreakdown(c)) return rows;
  const other = c.discovered - (c.crawled + c.queued + c.skipped + c.failed);
  if (other > 0) rows.push({ status: 'Other', label: 'Other', count: other });
  return rows;
}

// ---- FE-CRAWL-LIMIT-001: crawl page counts and the plan page limit (backend values only) ----

/** Any job-like payload that carries page counts (CrawlJob, CrawlHistoryItem, SeoOverviewSummary, report summary). */
export interface CrawlPageSource {
  pagesCrawled?: number;
  pagesFetched?: number;
  skippedByPlanLimit?: number;
  pageLimit?: number | null;
  limitReached?: boolean;
}

export interface CrawlPageView {
  /** Unique pages fetched by this one job; null = not reported. */
  fetched: number | null;
  /** Effective pages-per-website limit; null = not reported or unlimited. */
  limit: number | null;
  /** From the backend flag only; never worked out from fetched vs limit. */
  limitReached: boolean;
  /** Eligible URLs skipped because of the limit; null = not reported. */
  skippedByLimit: number | null;
}

/** One job's page figures. `pagesFetched` wins; older payloads fall back to `pagesCrawled`. Never sums jobs. */
export function crawlPageView(s: CrawlPageSource | null | undefined): CrawlPageView {
  return {
    fetched: s?.pagesFetched ?? s?.pagesCrawled ?? null,
    limit: s?.pageLimit ?? null,
    limitReached: s?.limitReached === true,
    skippedByLimit: s?.skippedByPlanLimit ?? null,
  };
}

/** "8 / 25 pages" when a limit is reported, otherwise "8 pages". */
export function pagesOfLimit(fetched: number, limit: number | null): string {
  return limit === null ? `${formatNumber(fetched)} page${fetched === 1 ? '' : 's'}` : `${formatNumber(fetched)} / ${formatNumber(limit)} pages`;
}

/** True when the job detail carries the Task 1 breakdown fields (newer backend). */
export function hasDetailedBreakdown(c: CrawlCounts): boolean {
  return c.uniqueEligible !== undefined || c.duplicates !== undefined || c.skippedByPlanLimit !== undefined;
}

export interface CrawlBreakdownRow {
  key: string;
  label: string;
  description: string;
  count: number;
}

/** Breakdown rows for one job. A metric the API did not send is left out, never computed. */
export function crawlBreakdownRows(c: CrawlCounts): CrawlBreakdownRow[] {
  const rows: Array<[string, string, string, number | undefined]> = [
    ['discovered', 'Discovered URLs', 'URLs found from the homepage, sitemap, seed URLs and internal links in this crawl.', c.discovered],
    ['uniqueEligible', 'Unique eligible URLs', 'Distinct URLs this crawl was allowed to fetch after removing duplicates and excluded URLs.', c.uniqueEligible],
    ['fetched', 'Pages fetched', 'Unique pages fetched in this crawl.', c.crawled],
    ['failed', 'Pages failed', 'Pages that could not be fetched in this crawl.', c.failed],
    ['duplicates', 'Duplicate URLs', 'Repeat discoveries of a URL already counted. They are not fetched or counted twice.', c.duplicates],
    ['skippedByPlanLimit', 'Skipped due to plan limit', "Eligible URLs not fetched because your plan's pages-per-website limit was reached.", c.skippedByPlanLimit],
  ];
  return rows
    .filter((r): r is [string, string, string, number] => typeof r[3] === 'number')
    .map(([key, label, description, count]) => ({ key, label, description, count }));
}

/** Returns a message when a crawl must not be started, otherwise null. */
export function startBlockedReason(opts: { verified: boolean; sources: CrawlSources | null; seedUrlCount: number }): string | null {
  if (!opts.verified) return 'Verify ownership of this website before starting an audit.';
  const { sources } = opts;
  if (sources && !sources.homepage && !sources.sitemap && !sources.seedUrls) return 'Select at least one discovery source.';
  // Seed URLs alone with an empty list discovers nothing; with another source selected the audit can still run.
  if (sources && sources.seedUrls && !sources.homepage && !sources.sitemap && opts.seedUrlCount === 0) {
    return 'Seed URLs is the only selected source but no seed URLs are configured. Add seed URLs or select Homepage or Sitemap.';
  }
  return null;
}

/** Friendly text for a failed Start Crawl. 402/409 are mapped defensively; the API currently returns 403 (unverified) and 429. */
export function crawlErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402:
      return 'Your plan does not allow another crawl right now. Upgrade your plan to continue.';
    case 403:
      return 'Verify ownership of this website before starting a crawl.';
    case 409:
      return 'A crawl for this website is already being processed. Refresh to see its status.';
    case 429: {
      const wait = retryAfterSeconds(e);
      return `Too many crawl requests. Please wait ${wait ? `${wait} seconds` : 'a moment'} and try again.`;
    }
    default:
      return toErrorMessage(e);
  }
}

const INDEXABILITY_DESCRIPTIONS: Record<CrawlIndexabilityCount['category'], string> = {
  Indexable: 'Pages search engines may index.',
  Noindex: 'Pages with a noindex directive (robots meta tag or X-Robots-Tag).',
  Nofollow: 'Indexable pages whose links search engines are asked not to follow.',
  Other: 'Pages blocked by robots.txt, redirected, or canonicalised to another URL, and any other state.',
};

/**
 * Design gap 1: the Crawl & Discovery indexability panel, built from the Technical SEO summary of the same audit. The design shows four
 * groups, so the backend's other classes (robots.txt blocked, canonical conflict, redirected, other) are added to Other. null when the audit
 * has no completed technical evaluation, so the panel says the data is not available instead of showing zeros.
 */
export function crawlIndexability(summary: TechnicalSummary | null | undefined): CrawlIndexabilityCount[] | null {
  if (!summary || summary.status !== 'Completed' || summary.indexability.length === 0) return null;
  const counts: Record<CrawlIndexabilityCount['category'], number> = { Indexable: 0, Noindex: 0, Nofollow: 0, Other: 0 };
  for (const row of summary.indexability) {
    const key = row.type === 'Indexable' || row.type === 'Noindex' || row.type === 'Nofollow' ? row.type : 'Other';
    counts[key] += row.pages;
  }
  return (Object.keys(counts) as CrawlIndexabilityCount['category'][]).map((category) => ({
    category, count: counts[category], description: INDEXABILITY_DESCRIPTIONS[category],
  }));
}

/** Design gap 1: the newest Completed crawl job in the history (newest first), whose analyses have results. */
export function latestCompletedJobId(items: ReadonlyArray<{ jobId: string; status: string }>): string | undefined {
  return items.find((i) => i.status === 'Completed')?.jobId;
}

/** Gap between tabs, in px; must match `column-gap` of `.so-onpage__nav` (used by OnPageHeader). */
export const TAB_GAP = 24;

/**
 * Design gap 3: how many tabs fit in one row of `available` px when the More button (`moreWidth`) is needed for the rest. Every tab fits when
 * the width is unknown (0, e.g. before layout or in tests). At least one tab always stays in the row.
 */
export function visibleTabCount(tabWidths: readonly number[], available: number, moreWidth: number, gap = TAB_GAP): number {
  if (available <= 0 || tabWidths.length === 0) return tabWidths.length;
  const rowWidth = (n: number) => tabWidths.slice(0, n).reduce((sum, w) => sum + w, 0) + gap * Math.max(0, n - 1);
  if (rowWidth(tabWidths.length) <= available) return tabWidths.length;
  let n = tabWidths.length - 1;
  while (n > 1 && rowWidth(n) + gap + moreWidth > available) n--;
  return n;
}
