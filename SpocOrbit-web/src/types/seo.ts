import type { CrawlJob, CrawlPageMetrics } from './crawl';
import type { IssueStatus } from './issueStatus';

export type SeoCategory = 'Content' | 'Indexability' | 'Links' | 'Media' | 'Security' | 'StructuredData' | 'CanonicalRedirects';
export type SeoSeverity = 'Info' | 'Warning' | 'Error';
/** GAP-18: the unified issue status, plus Resolved (only after a passed verification; requesting it answers 409). */
export type FindingStatus = IssueStatus | 'Resolved';

export interface SeoFinding {
  id: string;
  ruleCode: string;
  category: SeoCategory;
  severity: SeoSeverity;
  url: string;
  evidence: string | null;
  description: string;
  status: FindingStatus;
  firstSeenAt: string;
  lastSeenAt: string;
}

export interface SeoFindingSummary {
  total: number;
  errors: number;
  warnings: number;
  infos: number;
}

export interface SeoFindingsResponse {
  summary: SeoFindingSummary;
  findings: SeoFinding[];
}

export interface SeoFilters {
  category?: SeoCategory;
  severity?: SeoSeverity;
  status?: FindingStatus;
}

// DG-ON-001: GET /v1/websites/{id}/seo/overview. Lists are capped at 5 by the API.
// `summary` is null (and the lists empty) until a crawl has Completed.
/** FE-CRAWL-LIMIT-001: page metrics (optional) describe `latestCrawl`, the same job as `pagesCrawled`. */
export interface SeoOverviewSummary extends CrawlPageMetrics {
  pagesCrawled: number;
  errors: number;
  warnings: number;
  info: number;
  totalIssues: number;
}

export interface SeoTopIssue {
  ruleCode: string;
  category: SeoCategory;
  severity: SeoSeverity;
  pagesAffected: number;
  /** 0-100; null when the crawl recorded no pages. */
  percentageOfPages: number | null;
}

export interface SeoTopPage {
  url: string;
  issueCount: number;
}

export interface SeoOverview {
  website: { id: string; name: string; url: string; verificationStatus: string };
  /** The newest Completed crawl (or the requested one), not necessarily the newest job. */
  latestCrawl: CrawlJob | null;
  summary: SeoOverviewSummary | null;
  topIssues: SeoTopIssue[];
  topAffectedPages: SeoTopPage[];
  recentIssues: SeoFinding[];
}

export interface SeoAltTextSuggestion {
  imageUrl: string;
  suggestedAlt: string;
}

export interface SeoCopySuggestion {
  suggestedTitle: string | null;
  suggestedMetaDescription: string | null;
  rationale: string;
  suggestedH1: string | null;
  suggestedJsonLd: string | null;
  suggestedAltTexts: SeoAltTextSuggestion[] | null;
  /** Page-specific steps, filled for every SEO rule (older backends omit it). */
  howToFix?: string[] | null;
  /** Ready-to-paste HTML when the fix is a markup change (e.g. Twitter Card / Open Graph tags). */
  codeSnippet?: string | null;
}
