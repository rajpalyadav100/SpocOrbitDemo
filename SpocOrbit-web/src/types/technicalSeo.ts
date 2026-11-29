// DG-ON-004: Technical SEO & Indexability. Mirrors TechnicalSeoController / Application/Models/Technical (backend lands with BE-ON-004);
// the backend may return extra fields that the UI ignores. An audit id is a crawl job id. Evaluation is synchronous, so the run
// response is already 'Completed'. A rule with no open issue in the audit has status 'Resolved'. The robots.txt class of the indexability
// tab is labelled 'Robots.txt blocked' and is never merged into 'Noindex'.
import type { OnPageTabStatus } from './issueStatus';

export type TechSeverity = 'Error' | 'Warning' | 'Info';
/** GAP-24: the rule's unified status or this audit's IgnoredThisRun; 'Resolved' when nothing is affected. */
export type TechFindingStatus = OnPageTabStatus;
export type TechEvaluationStatus = 'NotEvaluated' | 'Queued' | 'Running' | 'Completed' | 'Failed';

/** Percentage change versus the previous audit. Only the metrics the backend could compare are present. */
export type TechnicalChanges = Partial<Record<'pagesAnalyzed' | 'errors' | 'warnings' | 'info' | 'indexabilityScore', number>>;

export interface TechnicalSummary {
  auditId: string;
  status: TechEvaluationStatus;
  rulesEvaluated: number;
  pagesAnalyzed: number;
  errors: number;
  warnings: number;
  info: number;
  /** SpocOrbit heuristic (0-100), not a Google ranking score. */
  indexabilityScore: number | null;
  changes: TechnicalChanges | null;
  categories: Array<{ category: string; count: number }>;
  indexability: Array<{ type: string; pages: number; percentage: number }>;
}

export interface TechnicalFinding {
  /** GAP-24: per evaluation and rule; the status endpoint takes it. */
  id: string;
  ruleCode: string;
  ruleName: string;
  category: string;
  severity: TechSeverity;
  affectedPages: number;
  status: TechFindingStatus;
  evidence: string | null;
  recommendation: string | null;
}

export interface IndexabilityRow {
  crawlPageId: string;
  url: string;
  indexability: string;
  robots: string | null;
  canonical: string | null;
  statusCode: number | null;
}

export interface CanonicalRow {
  crawlPageId: string;
  url: string;
  canonicalUrl: string | null;
  status: 'Valid' | 'Invalid' | 'Missing' | 'Warning';
  issue: string | null;
}

export interface RedirectRow {
  sourceUrl: string;
  targetUrl: string | null;
  redirectType: number | null;
  status: 'Valid' | 'Warning' | 'Error';
}

/** Page-level directives only (meta robots and X-Robots-Tag). robots.txt crawl restrictions are not part of this row. */
export interface RobotsRow {
  crawlPageId: string;
  url: string;
  robotsMeta: string | null;
  xRobotsTag: string | null;
  status: 'Allowed' | 'Blocked';
}

export interface ResponseHeaderRow {
  crawlPageId: string;
  url: string;
  statusCode: number | null;
  contentType: string | null;
  /** Bytes. */
  contentLength: number | null;
  cacheControl: string | null;
}

export interface TechnicalRun {
  auditId: string;
  startedAt: string;
  completedAt: string | null;
  scope: string;
  pages: number;
  issues: number;
  status: TechEvaluationStatus;
}

export interface TechnicalTrendPoint {
  auditId: string;
  at: string;
  totalIssues: number;
  errors: number;
}

export interface TechnicalRule {
  code: string;
  name: string;
  category: string;
  defaultSeverity: TechSeverity;
  currentSeverity: TechSeverity;
  version: string;
  enabled: boolean;
}

export interface UpdateRuleRequest {
  severity: TechSeverity;
  enabled: boolean;
}

export interface RunRuleEngineResponse {
  auditId: string;
  status: TechEvaluationStatus;
  message: string;
}

export interface TechnicalListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  status?: string;
  severity?: string;
  category?: string;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
}

/** GAP-05: tabs the CSV export supports (Robots and Response & Headers have none). */
export type TechExportScope = 'findings' | 'indexability' | 'canonicals' | 'redirects';

export interface TechExportParams extends Omit<TechnicalListParams, 'pageNumber' | 'pageSize'> {
  scope: TechExportScope;
}

export interface TechExportResult {
  blob: Blob;
  filename: string;
}
