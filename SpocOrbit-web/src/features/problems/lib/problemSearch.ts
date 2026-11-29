import type {
  FindingStatus, ProblemChangeStatus, ProblemFilters, ProblemSeverity, ProblemSource,
} from '../../../types/problems';

// DG-PROB-001 FE: the Problems filters live in the URL (ids and codes only; `q` is the one typed value).

export const PAGE_SIZES = [25, 50, 100] as const;
export const DEFAULT_PAGE_SIZE = 25;
/** The API refuses an offset above this (PROBLEMS.OFFSET_TOO_LARGE) and stops counting here. */
export const MAX_OFFSET = 10_000;
export const DEFAULT_SORT = '-severity';

export const SOURCES: ProblemSource[] = ['Seo', 'Accessibility'];
export const SEVERITIES: ProblemSeverity[] = ['Error', 'Warning', 'Info'];
export const CHANGE_STATUSES: ProblemChangeStatus[] = ['Baseline', 'New', 'Unchanged', 'Regressed', 'NotRechecked', 'Resolved'];
/** What an empty `change` means (the API default): every change status except Resolved. */
export const DEFAULT_CHANGE: ProblemChangeStatus[] = ['Baseline', 'New', 'Unchanged', 'Regressed', 'NotRechecked'];
export const WORKFLOW_STATUSES: FindingStatus[] = ['Open', 'Resolved', 'Ignored'];
const REVIEW_TYPES = ['Automated', 'NeedsReview'] as const;
export type ReviewTypeFilter = (typeof REVIEW_TYPES)[number];

const SORT_KEYS = ['severity', 'firstSeen', 'website', 'category', 'rule', 'url', 'occurrences', 'change'];
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const RULE_CODE = /^[A-Za-z0-9_.-]{1,64}$/;
export const MAX_WEBSITES = 50;
export const SEARCH_MIN = 2;
export const SEARCH_MAX = 100;

export interface ProblemQuery {
  websiteId: string[];
  category: ProblemSource[];
  severity: ProblemSeverity[];
  /** Empty = current problems (no Resolved). */
  change: ProblemChangeStatus[];
  status: FindingStatus[];
  ruleCode: string[];
  reviewType?: ReviewTypeFilter;
  q: string;
  sort: string;
  page: number;
  pageSize: number;
}

export const isGuid = (v: string | undefined | null): v is string => !!v && GUID.test(v);

const list = (raw: string | null): string[] => (raw ? raw.split(',').map((v) => v.trim()).filter(Boolean) : []);
const pickAll = <T extends string>(allowed: readonly T[], raw: string | null): T[] =>
  [...new Set(list(raw).filter((v): v is T => (allowed as readonly string[]).includes(v)))];

/** Reads the query string; unknown or invalid values are dropped. */
export function parseProblemSearch(search: URLSearchParams, defaultPageSize = DEFAULT_PAGE_SIZE): ProblemQuery {
  const reviewType = search.get('reviewType');
  const q = (search.get('q') ?? '').trim();
  const sort = search.get('sort') ?? '';
  const page = Number(search.get('page'));
  const pageSize = Number(search.get('pageSize'));
  return {
    websiteId: [...new Set(list(search.get('websiteId')).filter(isGuid))].slice(0, MAX_WEBSITES),
    category: pickAll(SOURCES, search.get('category')),
    severity: pickAll(SEVERITIES, search.get('severity')),
    change: pickAll(CHANGE_STATUSES, search.get('change')),
    status: pickAll(WORKFLOW_STATUSES, search.get('status')),
    ruleCode: [...new Set(list(search.get('ruleCode')).filter((c) => RULE_CODE.test(c)))],
    reviewType: (REVIEW_TYPES as readonly string[]).includes(reviewType ?? '') ? (reviewType as ReviewTypeFilter) : undefined,
    q: q.length >= SEARCH_MIN && q.length <= SEARCH_MAX ? q : '',
    sort: SORT_KEYS.includes(sort.replace(/^-/, '')) ? sort : DEFAULT_SORT,
    page: Number.isInteger(page) && page > 1 ? page : 1,
    pageSize: (PAGE_SIZES as readonly number[]).includes(pageSize) ? pageSize : defaultPageSize,
  };
}

/** Serialises a query, leaving out anything that equals its default. */
export function toProblemSearch(query: ProblemQuery, defaultPageSize = DEFAULT_PAGE_SIZE): URLSearchParams {
  const s = new URLSearchParams();
  const multi = ['websiteId', 'category', 'severity', 'change', 'status', 'ruleCode'] as const;
  for (const k of multi) if (query[k].length > 0) s.set(k, query[k].join(','));
  if (query.reviewType) s.set('reviewType', query.reviewType);
  if (query.q) s.set('q', query.q);
  if (query.sort !== DEFAULT_SORT) s.set('sort', query.sort);
  if (query.page > 1) s.set('page', String(query.page));
  if (query.pageSize !== defaultPageSize) s.set('pageSize', String(query.pageSize));
  return s;
}

export const EMPTY_QUERY: ProblemQuery = {
  websiteId: [], category: [], severity: [], change: [], status: [], ruleCode: [], q: '',
  sort: DEFAULT_SORT, page: 1, pageSize: DEFAULT_PAGE_SIZE,
};

/** Builds the API parameters (comma-separated lists). `withPaging: false` is for the summary counts. */
export function toApiFilters(query: ProblemQuery, withPaging = true): ProblemFilters {
  const f: ProblemFilters = {};
  if (query.websiteId.length) f.websiteIds = query.websiteId.join(',');
  if (query.category.length) f.sources = query.category.join(',');
  if (query.severity.length) f.severities = query.severity.join(',');
  if (query.change.length) f.changes = query.change.join(',');
  if (query.status.length) f.workflowStatuses = query.status.join(',');
  if (query.ruleCode.length) f.ruleCodes = query.ruleCode.join(',');
  if (query.reviewType) f.reviewType = query.reviewType;
  if (query.q) f.search = query.q;
  if (withPaging) {
    f.sort = query.sort;
    f.page = query.page;
    f.pageSize = query.pageSize;
  }
  return f;
}

/** Reviewing type only makes sense when Accessibility is the only (or no) category. */
export const showsReviewType = (query: ProblemQuery): boolean =>
  query.category.length === 0 || (query.category.length === 1 && query.category[0] === 'Accessibility');

export const hasActiveFilters = (query: ProblemQuery): boolean =>
  query.websiteId.length + query.category.length + query.severity.length + query.change.length +
    query.status.length + query.ruleCode.length > 0 || !!query.reviewType || !!query.q;

/** Last page a user may open: bounded by the result count and by the API's offset cap. */
export function maxPage(totalCount: number, pageSize: number, maxOffset = MAX_OFFSET): number {
  const byTotal = Math.max(Math.ceil(totalCount / pageSize), 1);
  const byOffset = Math.floor(maxOffset / pageSize) + 1;
  return Math.min(byTotal, byOffset);
}

export function problemsPath(query: Partial<ProblemQuery> = {}): string {
  const search = toProblemSearch({ ...EMPTY_QUERY, ...query }).toString();
  return search ? `/problems?${search}` : '/problems';
}

export const problemPath = (source: ProblemSource, findingId: string): string => `/problems/${source}/${findingId}`;
