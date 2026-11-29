// DG-ON-007: Internal Link and Image Analysis. Mirrors LinksImagesController / Application/Models/LinksImages/LinksImagesModels.cs (BE-ON-007).
// The backend omits null fields, so every nullable value is optional here. An audit id is a crawl job id.

import type { IssueStatus } from './issueStatus';

export type LiAnalysisStatus = 'NotEvaluated' | 'Pending' | 'Running' | 'Completed' | 'CompletedWithErrors';
export type LiSeverity = 'Error' | 'Warning' | 'Info';
/**
 * Resolved = no affected page in this audit (never set by a user). GAP-18: the unified issue status (Fixed = a user's unverified claim) applies to the rule
 * for the whole website; GAP-10: IgnoredThisRun applies to one audit only.
 */
export type LiIssueStatus = IssueStatus | 'Resolved' | 'IgnoredThisRun';
export type LiIssueType = 'Link' | 'Image';
/** The four tabs. */
export type LiTabKey = 'link-issues' | 'image-issues' | 'internal-links' | 'images';
export type LiExportScope = 'issues' | 'links' | 'images';

export interface LiRunResult {
  auditId: string;
  runId: string;
  status: LiAnalysisStatus | string;
  message: string;
  alreadyInProgress: boolean;
}

/** One bar or segment of an analytics panel. */
export interface LiBucket {
  key: string;
  label: string;
  count: number;
}

export interface LiCoverage {
  pagesDiscovered: number;
  pagesCrawled: number;
  pagesExtracted: number;
  coveragePercent: number;
}

export interface LiSummary {
  websiteId: string;
  auditId: string;
  status: LiAnalysisStatus;
  evaluatedAt?: string | null;
  ruleSetVersion?: string | null;
  totalInternalLinks: number;
  /** Links to other sites. */
  outgoingLinks: number;
  brokenInternalLinks: number;
  redirectingInternalLinks: number;
  /** Candidates, not confirmed orphans. */
  orphanPageCandidates: number;
  imagesAnalyzed: number;
  imageIssues: number;
  linkIssueDistribution: LiBucket[];
  imageIssueDistribution: LiBucket[];
  internalLinkDistribution: LiBucket[];
  /** Backend-written observations; the UI only picks the icon from `tone`. */
  keyInsights: Array<{ tone: 'success' | 'warning' | 'info'; text: string }>;
  coverage?: LiCoverage;
  failedRules?: string[];
  tabCounts: { linkIssues: number; imageIssues: number; internalLinks: number; images: number };
  /**
   * GAP-11: % change of each KPI versus the previous analyzed audit, computed by the backend and keyed by the KPI field name.
   * A key is missing when the previous value was zero; null or absent when there is no earlier audit to compare with.
   */
  changes?: Partial<Record<LiKpiKey, number>> | null;
}

/** GAP-11: the summary fields shown as KPI cards (and the keys of `LiSummary.changes`). */
export type LiKpiKey =
  | 'totalInternalLinks' | 'outgoingLinks' | 'brokenInternalLinks' | 'redirectingInternalLinks' | 'orphanPageCandidates' | 'imagesAnalyzed' | 'imageIssues';

/** One row per rule. */
export interface LiIssue {
  id: string;
  ruleCode: string;
  ruleName: string;
  type: LiIssueType;
  category: string;
  severity: LiSeverity;
  ruleVersion: string;
  affectedPages: number;
  occurrences: number;
  status: LiIssueStatus;
  sampleEvidence?: string | null;
  recommendation: string;
  firstDetectedAt?: string | null;
  lastDetectedAt?: string | null;
}

/** One occurrence: the referring page and, depending on the rule, the target link (HTTP and redirect information) or the image. */
export interface LiAffectedPage {
  crawlPageId: string;
  url: string;
  evidence: string;
  targetUrl?: string | null;
  httpStatus?: number | null;
  finalUrl?: string | null;
  redirectHops?: number | null;
  imageUrl?: string | null;
  /** Design gap 5: the link's anchor text, the image's alt text and when the referring page was fetched (null when unknown or older audits). */
  anchorText?: string | null;
  altText?: string | null;
  lastCrawledAt?: string | null;
}

export interface LiHistoryEntry {
  auditId: string;
  evaluatedAt: string;
  affectedPages: number;
  status: LiIssueStatus;
}

export interface LiIssueDetail {
  issue: LiIssue;
  auditId: string;
  ruleVersion: string;
  description: string;
  recommendation: string;
  recommendedAction: string;
  /** The real occurrence count; `affectedPages` holds at most the first N. */
  totalOccurrences: number;
  affectedPages: LiAffectedPage[];
  example?: LiAffectedPage | null;
  evaluatedAt?: string | null;
  coverage?: LiCoverage;
  history: LiHistoryEntry[];
}

/** GAP-18: the unified issue status applies to the rule for the whole website (including later audits); GAP-10: IgnoredThisRun applies to this audit only.
 * Resolved is never requested. */
export interface LiStatusUpdate {
  status: IssueStatus | 'IgnoredThisRun';
}

export interface LiStatusResult {
  issueId: string;
  ruleCode: string;
  status: LiIssueStatus;
  findingsUpdated: number;
}

/** An internal or external link occurrence. `validationStatus` is NotChecked, Checked, Skipped or Failed. */
export interface LiLinkRow {
  id: string;
  sourcePageId: string;
  sourceUrl: string;
  targetUrl: string;
  targetPageId?: string | null;
  linkType: string;
  anchorText?: string | null;
  httpStatusCode?: number | null;
  finalUrl?: string | null;
  redirectHopCount?: number | null;
  isRedirect: boolean;
  isBroken?: boolean | null;
  validationStatus: string;
  checkedAt?: string | null;
  incomingLinkCount: number;
  outgoingLinkCount: number;
}

/** `altStatus` is Missing, Empty or Present. `validationStatus` is NotChecked, Available, Broken, Skipped or Failed. */
export interface LiImageRow {
  id: string;
  pageId: string;
  pageUrl: string;
  imageUrl: string;
  altText?: string | null;
  altStatus: string;
  widthAttribute?: number | null;
  heightAttribute?: number | null;
  naturalWidth?: number | null;
  naturalHeight?: number | null;
  fileSizeBytes?: number | null;
  contentType?: string | null;
  format?: string | null;
  validationStatus: string;
  httpStatusCode?: number | null;
  checkedAt?: string | null;
}

/** Every list endpoint takes paging plus the filters that apply to its tab. `pageNumber` is sent as `page`. */
export interface LiListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  /** Issues: 'Link' | 'Image'. */
  type?: LiIssueType;
  status?: string;
  severity?: string;
  category?: string;
  ruleCode?: string;
  /** Links: Internal | External. */
  linkType?: string;
  /** Links: 'true' | 'false'. */
  redirecting?: string;
  altStatus?: string;
  format?: string;
  validationStatus?: string;
  /** Images: MissingAlt | LargePayload | MissingDimensions | Broken. */
  issue?: string;
}

export interface LiExportParams extends Omit<LiListParams, 'pageNumber' | 'pageSize'> {
  scope: LiExportScope;
}

export interface LiExportResult {
  blob: Blob;
  filename: string;
}
