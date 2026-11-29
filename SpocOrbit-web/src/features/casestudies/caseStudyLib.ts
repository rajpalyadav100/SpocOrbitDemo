import { CASE_STUDIES_PATH } from '../../components/publicNav';
import { CASE_STUDIES, CASE_STUDY_FILTERS, FEATURED_CASE_STUDY } from './caseStudyContent';
import type { CaseStudy, CaseStudyFilterValue } from './caseStudyTypes';

/**
 * FE-CASE-001: filtering and paths for the Case Studies page. Pure functions over the static content; when a
 * case-study API exists, these are the seam it replaces.
 */

const FILTER_KEYS = CASE_STUDY_FILTERS.map((f) => f.key);

/** Parses the ?category= value; anything unknown falls back to All Case Studies. */
export const toCaseStudyFilter = (value: string | null): CaseStudyFilterValue =>
  FILTER_KEYS.includes(value as CaseStudyFilterValue) ? (value as CaseStudyFilterValue) : 'all';

/** Grid cards matching the filter, in reference order. */
export const filterCaseStudies = (list: CaseStudy[], filter: CaseStudyFilterValue): CaseStudy[] =>
  filter === 'all' ? list : list.filter((c) => c.filterKey === filter);

export const caseStudyPath = (slug: string): string => `${CASE_STUDIES_PATH}/${slug}`;

export const findCaseStudy = (slug: string | undefined): CaseStudy | undefined =>
  [FEATURED_CASE_STUDY, ...CASE_STUDIES].find((c) => c.slug === slug);
