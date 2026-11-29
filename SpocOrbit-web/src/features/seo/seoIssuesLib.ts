import type { ProblemDashboardStatus, ProblemFilters, ProblemSeverity } from '../../types/problems';
import { pageNumberOf, pageSizeOf } from '../onpage/metadata/lib';

// FE-ON-016: pure helpers for the SEO Issues - Findings page. Data comes from GET /v1/problems with source=Seo.

type Option = { value: string; label: string };

/** SeoCategory values the backend accepts (the story's wording differs; the API is the contract). */
export const SEO_CATEGORIES: ReadonlyArray<Option> = [
  { value: 'Content', label: 'Content' },
  { value: 'Indexability', label: 'Indexability' },
  { value: 'Links', label: 'Links' },
  { value: 'Media', label: 'Media' },
  { value: 'Security', label: 'Security' },
  { value: 'StructuredData', label: 'Structured Data' },
  { value: 'CanonicalRedirects', label: 'Canonical & Redirects' },
];

export const SEVERITY_OPTIONS: ReadonlyArray<Option> = [
  { value: 'Error', label: 'Error' },
  { value: 'Warning', label: 'Warning' },
  { value: 'Info', label: 'Info' },
];

/** Problem lifecycle statuses (ProblemDashboardStatus). */
export const STATUS_OPTIONS: ReadonlyArray<Option> = [
  { value: 'New', label: 'New' },
  { value: 'Confirmed', label: 'Confirmed' },
  { value: 'Regressed', label: 'Regressed' },
  { value: 'Resolved', label: 'Resolved' },
  { value: 'Ignored', label: 'Ignored' },
];

export const DEFAULT_SORT = '-firstSeen';

export const SORT_OPTIONS: ReadonlyArray<Option> = [
  { value: '-firstSeen', label: 'Newest' },
  { value: 'firstSeen', label: 'Oldest' },
  { value: '-severity', label: 'Severity (high to low)' },
  { value: 'severity', label: 'Severity (low to high)' },
  { value: 'rule', label: 'Issue code (A-Z)' },
  { value: 'category', label: 'Category (A-Z)' },
];

/** Sort keys the backend allows (ProblemFilterRequest), each ascending or descending. */
const SORT_KEYS = ['severity', 'firstSeen', 'category', 'rule', 'url'];

const pick = (value: string | null, options: ReadonlyArray<Option>): string | undefined =>
  options.some((o) => o.value === value) ? value! : undefined;

export function sortOf(params: URLSearchParams): string {
  const raw = params.get('sort') ?? '';
  return SORT_KEYS.includes(raw.replace(/^-/, '')) ? raw : DEFAULT_SORT;
}

/** URL -> API filters. Only validated values are sent; search shorter than 2 characters is dropped by the API layer. */
export function toFindingFilters(params: URLSearchParams, websiteId: string): ProblemFilters {
  return {
    websiteId,
    source: 'Seo',
    search: params.get('q')?.trim() || undefined,
    category: pick(params.get('category'), SEO_CATEGORIES),
    severity: pick(params.get('severity'), SEVERITY_OPTIONS) as ProblemSeverity | undefined,
    status: pick(params.get('status'), STATUS_OPTIONS) as ProblemDashboardStatus | undefined,
    sort: sortOf(params),
    page: pageNumberOf(params),
    pageSize: pageSizeOf(params),
  };
}

/** True when any search or filter is active (drives the "no match" empty state and Clear All). */
export const hasActiveFilters = (params: URLSearchParams): boolean =>
  ['q', 'category', 'severity', 'status'].some((k) => !!params.get(k)?.trim());

export const categoryLabel = (value: string): string => SEO_CATEGORIES.find((c) => c.value === value)?.label ?? value;

/** Status changes the backend allows from the findings list (Resolved needs a verification, so it is not offered). */
export type ListStatusChange = 'Ignored' | 'Open';
