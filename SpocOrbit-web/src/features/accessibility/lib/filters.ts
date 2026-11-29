import type { A11yFilters, A11yPrinciple, A11yReviewType, A11ySeverity, A11yWcagLevel, FindingStatus } from '../../../types/a11y';

// DG-A11Y-001: filters live in the URL query string (ids and codes only; `url` is the one user-typed value).
export const A11Y_SEVERITIES: A11ySeverity[] = ['Error', 'Warning', 'Info'];
export const A11Y_STATUSES: FindingStatus[] = ['Open', 'Resolved', 'Ignored'];
export const A11Y_REVIEW_TYPES: A11yReviewType[] = ['Automated', 'NeedsReview'];
export const A11Y_WCAG_LEVELS: A11yWcagLevel[] = ['A', 'AA', 'AAA', 'BestPractice'];
export const A11Y_PRINCIPLES: A11yPrinciple[] = ['Perceivable', 'Operable', 'Understandable', 'Robust'];

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const RULE_CODE = /^[A-Za-z0-9_.-]{1,64}$/;
const SORT = /^-?(severity|url|elementCount|ruleCode|detectedAt)$/;

export const isGuid = (v: string | undefined): v is string => !!v && GUID.test(v);

const pick = <T extends string>(allowed: readonly T[], v: string | null): T | undefined =>
  v !== null && (allowed as readonly string[]).includes(v) ? (v as T) : undefined;

/** Reads filters from the query string; unknown or invalid values are dropped. */
export function parseFiltersFromSearch(search: URLSearchParams): A11yFilters {
  const f: A11yFilters = {};
  const severity = pick(A11Y_SEVERITIES, search.get('severity'));
  if (severity) f.severity = severity;
  const status = pick(A11Y_STATUSES, search.get('status'));
  if (status) f.status = status;
  const reviewType = pick(A11Y_REVIEW_TYPES, search.get('reviewType'));
  if (reviewType) f.reviewType = reviewType;
  const wcagLevel = pick(A11Y_WCAG_LEVELS, search.get('wcagLevel'));
  if (wcagLevel) f.wcagLevel = wcagLevel;
  const principle = pick(A11Y_PRINCIPLES, search.get('principle'));
  if (principle) f.principle = principle;
  const ruleCode = search.get('ruleCode');
  if (ruleCode && RULE_CODE.test(ruleCode)) f.ruleCode = ruleCode;
  const url = search.get('url')?.trim();
  if (url && url.length >= 2 && url.length <= 200) f.url = url;
  const crawlJobId = search.get('crawlJobId');
  if (crawlJobId && GUID.test(crawlJobId)) f.crawlJobId = crawlJobId;
  const sort = search.get('sort');
  if (sort && SORT.test(sort)) f.sort = sort;
  const page = Number(search.get('page'));
  if (Number.isInteger(page) && page > 1) f.page = page;
  return f;
}

export function filtersToSearch(f: A11yFilters): URLSearchParams {
  const s = new URLSearchParams();
  const keys = ['crawlJobId', 'severity', 'reviewType', 'wcagLevel', 'principle', 'ruleCode', 'status', 'url', 'sort'] as const;
  for (const k of keys) {
    const v = f[k];
    if (v) s.set(k, v);
  }
  if (f.page && f.page > 1) s.set('page', String(f.page));
  return s;
}

export const accessibilityPath = (websiteId: string) => `/websites/${websiteId}/accessibility`;
/** Exported for DG-PROB-001 (Problem Dashboard rows link to the issue detail route). */
export const accessibilityIssuePath = (websiteId: string, findingId: string) =>
  `/websites/${websiteId}/accessibility/issues/${findingId}`;
export const accessibilityPagesPath = (websiteId: string) => `/websites/${websiteId}/accessibility/pages`;
