// DG-ON-006: Content Quality & Page Relevance. Mirrors ContentAnalysisController / Application/Models/Content/ContentAnalysisModels.cs (BE-ON-006);
// the backend may return extra fields that the UI ignores, and omits null fields, so every nullable value is optional here.
// An audit id is a crawl job id.

import type { IssueStatus } from './issueStatus';

export type CqAnalysisStatus = 'NotEvaluated' | 'Pending' | 'Running' | 'Completed' | 'CompletedWithErrors';
export type CqSeverity = 'Error' | 'Warning' | 'Info';
/** Resolved = no affected pages (set by the backend after a passed verification). GAP-18: a user sets the unified issue status, applied to the rule
 * for the whole website; GAP-34: IgnoredThisRun applies to this audit only. */
export type CqIssueStatus = IssueStatus | 'Resolved' | 'IgnoredThisRun';
export type CqQuality = 'Good' | 'NeedsImprovement' | 'Poor';
/** 'Identical' or 'Near'. */
export type CqSimilarityKind = 'Identical' | 'Near';

export interface CqRunResult {
  auditId: string;
  runId: string;
  status: CqAnalysisStatus | string;
  message: string;
  alreadyInProgress: boolean;
}

/** A KPI card. `percent` is a share of analyzed pages and `change` the % change versus the previous audit; both are absent when unknown. */
export interface CqKpi {
  value: number;
  percent?: number | null;
  change?: number | null;
}

export interface CqSummary {
  websiteId: string;
  auditId: string;
  status: CqAnalysisStatus;
  evaluatedAt?: string | null;
  pagesNotAnalyzed?: number;
  pagesAwaitingReextraction?: number;
  /** 'Unavailable' while no target context is mapped. */
  relevanceStatus?: string;
  guidanceNote?: string;
  kpis: {
    pagesAnalyzed: CqKpi;
    pagesWithMainContent: CqKpi;
    similarityCandidates: CqKpi;
    thinContentPages: CqKpi;
    pagesWithTargetContext: CqKpi;
    /** `value` is a score out of 100. */
    contentQualityScore: CqKpi;
  };
  /** `category` is the filter value of the Issues table; `label` is its display name. */
  categories: Array<{ category: string; label: string; count: number }>;
  distribution: Array<{ quality: CqQuality; pages: number; percentage: number }>;
  /** Backend-written observations; the UI only picks the icon from `tone`. */
  insights: Array<{ tone: 'success' | 'warning' | 'info'; text: string }>;
  /** Rules for the Rule filter. */
  rules: Array<{ ruleCode: string; ruleName: string }>;
  tabCounts: { issues: number; pages: number; similarity: number; recommendations: number };
}

export interface CqIssue {
  id: string;
  ruleCode: string;
  ruleName: string;
  issueKind: string;
  category: string;
  severity: CqSeverity;
  affectedPages: number;
  /** Share of analyzed pages, 0-100. */
  affectedPercentage: number;
  status: CqIssueStatus;
  sampleEvidence?: string | null;
  recommendation: string;
  /** Guidance rules are not ranking penalties. */
  isGuidance: boolean;
  firstDetectedAt?: string | null;
  lastDetectedAt?: string | null;
}

/** 'Analyzed' | 'Failed' | 'Skipped' | 'Pending' | 'NotExtracted' | 'NeedsReextraction'. */
export interface CqPageRow {
  crawlPageId: string;
  url: string;
  title?: string | null;
  /** Article, Product, Landing, Service, Utility or General. */
  pageType: string;
  wordCount?: number | null;
  /** 0-100; absent for pages that were not analyzed. */
  qualityScore?: number | null;
  issueCount: number;
  status: string;
  lastCrawledAt?: string | null;
  language?: string | null;
  /** Set when the page belongs to a similarity group. */
  similarityGroupId?: string | null;
}

/** A review candidate, never a confirmed duplicate. `score` is a ratio from 0 to 1. */
export interface CqSimilarityRow {
  primaryPageId: string;
  primaryUrl: string;
  similarPageId: string;
  similarUrl: string;
  score: number;
  kind: CqSimilarityKind;
}

export interface CqAffectedPage {
  crawlPageId: string;
  url: string;
  title?: string | null;
  pageType: string;
  wordCount?: number | null;
  lastCrawledAt?: string | null;
  evidence: string;
  actual?: string | null;
  expected?: string | null;
  /** Ratio 0-1, similarity rules only. */
  similarity?: number | null;
  relatedUrl?: string | null;
}

export interface CqIssueDetail {
  issue: CqIssue;
  auditId: string;
  ruleVersion: string;
  description: string;
  recommendation: {
    ruleCode: string;
    ruleName: string;
    severity: CqSeverity;
    affectedPages: number;
    recommendation: string;
    recommendedAction: string;
  };
}

export interface CqEvidenceItem {
  crawlPageId: string;
  url: string;
  evidence: string;
  actual?: string | null;
  expected?: string | null;
  /** Ratio 0-1, similarity rules only. */
  similarity?: number | null;
  relatedUrl?: string | null;
  /** Short matching excerpts of the two pages' main content, similarity rules only. */
  primarySample?: string | null;
  relatedSample?: string | null;
}

export interface CqEvidence {
  issueId: string;
  ruleCode: string;
  note: string;
  items: CqEvidenceItem[];
}

export interface CqHistoryEntry {
  auditId: string;
  evaluatedAt: string;
  affectedPages: number;
  status: CqIssueStatus;
}

/** GAP-18: one of the unified issue statuses, applied to the rule for the whole website; GAP-34: or IgnoredThisRun, for this audit only. */
export interface CqStatusUpdate {
  status: IssueStatus | 'IgnoredThisRun';
}

export interface CqStatusResult {
  issueId: string;
  ruleCode: string;
  status: CqIssueStatus;
  findingsUpdated: number;
}

export interface CqListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  status?: string;
  severity?: string;
  category?: string;
  ruleCode?: string;
  pageType?: string;
  /** Pages: 'WithIssues' | 'None'. */
  issueState?: string;
  /** Similarity: 'Identical' | 'Near'. */
  kind?: string;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
}

export type CqExportScope = 'issues' | 'pages';

export interface CqExportParams extends Omit<CqListParams, 'pageNumber' | 'pageSize' | 'sortBy' | 'sortDirection' | 'kind'> {
  scope: CqExportScope;
}

export interface CqExportResult {
  blob: Blob;
  filename: string;
}
