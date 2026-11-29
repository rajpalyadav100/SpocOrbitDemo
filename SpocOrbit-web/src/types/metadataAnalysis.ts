// DG-ON-005: Metadata & Heading Analysis. Mirrors MetadataAnalysisController / Application/Models/Metadata/MetadataAnalysisModels.cs
// (BE-ON-005); the backend may return extra fields that the UI ignores. An audit id is a crawl job id.
import type { OnPageTabStatus } from './issueStatus';

/** 'Pending' = queued. 'CompletedWithErrors' = finished, but at least one rule failed (results are shown). */
export type MdAnalysisStatus = 'NotEvaluated' | 'Pending' | 'Running' | 'Completed' | 'CompletedWithErrors';
export type MdSeverity = 'Error' | 'Warning' | 'Info';
/** A rule with no affected pages in the audit is 'Resolved'; otherwise GAP-24: the rule's unified status or this audit's IgnoredThisRun. */
export type MdIssueStatus = OnPageTabStatus;
export type MdIssueGroup = 'Metadata' | 'Heading';
/** Extraction/analysis status of a page; independent of indexability. */
export type MdPageStatus = 'Analyzed' | 'Failed' | 'Skipped' | 'Pending' | 'NotExtracted';

export interface MdRunResult {
  auditId: string;
  evaluationId: string;
  status: MdAnalysisStatus | string;
  message: string;
  alreadyInProgress: boolean;
}

export interface MdSummary {
  websiteId: string;
  auditId: string;
  status: MdAnalysisStatus;
  evaluatedAt: string | null;
  ruleSetVersion: string | null;
  totalPagesAnalyzed: number;
  /** Pages without completed extraction (or redirect sources); reported separately, never as missing metadata. */
  pagesNotAnalyzed: number;
  pagesWithTitle: number;
  pagesWithMetaDescription: number;
  pagesWithH1: number;
  totalMetadataIssues: number;
  totalHeadingIssues: number;
  /** `type` is the rule name (e.g. 'Missing Title'); `ruleCode` is the filter value. */
  metadataIssuesByType: Array<{ ruleCode: string; type: string; count: number }>;
  headingStructure: {
    properSingleH1: number; multipleH1: number; missingH1: number;
    properSingleH1Percent: number; multipleH1Percent: number; missingH1Percent: number;
  };
  keyInsights: {
    pagesWithTitlePercent: number; pagesWithMetaDescriptionPercent: number; pagesWithHeadingsPercent: number;
    pagesMissingH1: number; pagesWithMultipleH1: number;
  };
  /** Percentage change versus the previous analyzed audit (keys: pagesAnalyzed, metadataIssues, headingIssues); null when none. */
  changes: Record<string, number> | null;
  guidanceNote: string;
}

export interface MdPageRow {
  crawlPageId: string;
  url: string;
  title: string | null;
  canonicalUrl: string | null;
  /** 'Indexable' | 'Noindex' | 'Nofollow' | ... | 'Unknown'. Independent of `status`. */
  indexability: string;
  issueCount: number;
  wordCount: number | null;
  lastCrawledAt: string | null;
  status: MdPageStatus;
  contentType: string | null;
}

export interface MdIssue {
  id: string;
  ruleCode: string;
  ruleName: string;
  /** 'Metadata' or 'Heading'. */
  issueType: MdIssueGroup;
  /** Stable machine label, e.g. 'MissingH1', 'MultipleH1', 'SkippedHeadingLevel'. */
  issueKind: string;
  category: string;
  severity: MdSeverity;
  affectedPages: number;
  /** Share of analyzed pages, 0-100. */
  affectedPercentage: number;
  status: MdIssueStatus;
  sampleEvidence: string | null;
  recommendation: string;
  /** Length-style rules are guidance, not a ranking penalty. */
  isGuidance: boolean;
  firstDetectedAt: string | null;
  lastDetectedAt: string | null;
}

/** Recommendations are not paged and carry no issue id; the issue is found by `ruleCode`. */
export interface MdRecommendation {
  ruleCode: string;
  ruleName: string;
  issueType: MdIssueGroup;
  severity: MdSeverity;
  affectedPages: number;
  recommendation: string;
  lengthGuidance: string | null;
  recommendedAction: string;
}

export interface MdAffectedPage {
  crawlPageId: string;
  url: string;
  title: string | null;
  indexability: string;
  wordCount: number | null;
  lastCrawledAt: string | null;
  evidence: string;
  actual: string | null;
  expected: string | null;
}

export interface MdExample {
  crawlPageId: string;
  url: string;
  title: string | null;
  /** The extracted value; null when the value is missing. */
  actual: string | null;
  expected: string | null;
  evidence: string;
  pageFactsReference: string;
}

export interface MdIssueDetail {
  issue: MdIssue;
  auditId: string;
  ruleVersion: string;
  description: string;
  example: MdExample | null;
  recommendation: MdRecommendation;
  history: Array<{ auditId: string; evaluatedAt: string; affectedPages: number; status: MdIssueStatus }>;
}

/** Query of the list endpoints; each endpoint reads only the fields it supports. */
export interface MdListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  status?: string;
  indexability?: string;
  /** Pages: 'Metadata' | 'Heading' | 'None'. */
  issueCategory?: string;
  contentType?: string;
  severity?: string;
  /** Issues: the rule's category (e.g. 'Page Structure'). */
  category?: string;
  /** Issues: 'Metadata' | 'Heading'. */
  issueType?: MdIssueGroup;
  ruleCode?: string;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
}

export type MdExportScope = 'pages' | 'issues';

export interface MdExportParams extends Omit<MdListParams, 'pageNumber' | 'pageSize' | 'sortBy' | 'sortDirection'> {
  scope: MdExportScope;
}

export interface MdExportResult {
  blob: Blob;
  filename: string;
}
