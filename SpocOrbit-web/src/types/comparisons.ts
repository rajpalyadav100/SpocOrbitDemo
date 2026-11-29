export type ComparisonClassification = 'Baseline' | 'New' | 'Resolved' | 'Unchanged' | 'Regressed';

export interface ComparisonSummary {
  id: string;
  crawlJobId: string;
  previousCrawlJobId: string | null;
  isBaseline: boolean;
  newCount: number;
  resolvedCount: number;
  unchangedCount: number;
  regressedCount: number;
  baselineCount: number;
  createdAt: string;
}

export interface ComparisonItem {
  source: 'Seo' | 'Accessibility';
  findingId: string;
  fingerprint: string;
  ruleCode: string;
  classification: ComparisonClassification;
}

export interface ComparisonDetail {
  summary: ComparisonSummary;
  items: ComparisonItem[];
}
