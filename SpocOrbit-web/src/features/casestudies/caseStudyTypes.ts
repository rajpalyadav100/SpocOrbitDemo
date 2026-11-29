import type { IconComponent } from '../../components/icons';

/** FE-CASE-001: content model for the public Case Studies page (static until a case-study API exists). */

export type CaseStudyFilterKey = 'saas' | 'education' | 'healthcare' | 'ecommerce' | 'agency';
/** 'all' is the All Case Studies filter. */
export type CaseStudyFilterValue = 'all' | CaseStudyFilterKey;

export interface CaseStudyFilter {
  key: CaseStudyFilterValue;
  label: string;
  icon: IconComponent;
}

export interface CaseStudyMetric {
  value: string;
  label: string;
}

export interface CaseStudyImage {
  src: string;
  alt: string;
  width: number;
  height: number;
}

export interface CaseStudy {
  slug: string;
  company: string;
  title: string;
  summary?: string;
  /** Badge text from the reference (e.g. "Automotive"); independent of the filter it belongs to. */
  industryLabel: string;
  /** Filter the study appears under besides All; null = shown under All only. */
  filterKey: CaseStudyFilterKey | null;
  image: CaseStudyImage;
  metrics: CaseStudyMetric[];
}
