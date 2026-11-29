// DG-ON-013 (FE-ON-013-F1): Audit Monitoring, History, Comparison and Issue Lifecycle.
// Hand-copied from SpocOrbit.Platform: Models/AuditHistory/AuditHistoryModels.cs, AuditHistoryController and IssueLifecycleController.
// Change these together with `api/auditMonitoringApi.ts` when the backend contract changes.

import type { IssueStatus } from './issueStatus';

export type AmClassification = 'New' | 'Resolved' | 'Persistent' | 'Regressed';
export type AmAuditStatus = 'Queued' | 'Running' | 'Completed' | 'Failed' | 'Cancelled';
/** Backend snapshot types ("Reaudit" is shown as "Re-audit"). */
export type AmAuditType = 'Audit' | 'Manual' | 'Scheduled' | 'Reaudit';
/** The backend maps Info/Warning/Error onto these four levels; Critical is not produced yet. */
export type AmSeverity = 'Critical' | 'High' | 'Medium' | 'Low';
/** GAP-18: the unified issue status, set from any tab. `None` is the pre-GAP-18 name of Open (kept for old history events). */
export type AmReviewStatus = IssueStatus | 'None';
/** Available | Partial | Unavailable. */
export type AmDataState = 'Available' | 'Partial' | 'Unavailable';

// ---- Dashboard: GET websites/{id}/audit-monitoring/overview?from&to ----

export interface AmPeriodStats {
  totalAudits: number;
  completedAudits: number;
  failedAudits: number;
  cancelledAudits: number;
  newIssues: number;
  resolvedIssues: number;
  regressedIssues: number;
}

export interface AmTrendPoint {
  snapshotId: string;
  date: string;
  totalIssues: number;
  newIssues: number;
  resolvedIssues: number;
  regressedIssues: number;
  overallScore: number | null;
}

export interface AmDistributionItem {
  key: string;
  count: number;
}

export interface AmSeverityCounts {
  critical: number;
  high: number;
  medium: number;
  low: number;
}

export interface AmOverview {
  websiteId: string;
  from: string;
  to: string;
  current: AmPeriodStats;
  /** null when there is no previous period to compare with. */
  previous: AmPeriodStats | null;
  persistentIssues: number;
  trend: AmTrendPoint[];
  /** Keys: New, Persistent, Resolved, Regressed. */
  lifecycleDistribution: AmDistributionItem[];
  severityDistribution: AmSeverityCounts | null;
  dataState: AmDataState;
}

// ---- History: GET websites/{id}/audit-history ----

export interface AmHistoryItem {
  snapshotId: string;
  auditId: string;
  websiteId: string;
  name: string;
  auditType: AmAuditType;
  auditStatus: AmAuditStatus;
  startedAt: string | null;
  completedAt: string | null;
  pagesScanned: number;
  totalIssues: number;
  newIssues: number;
  resolvedIssues: number;
  persistentIssues: number;
  regressedIssues: number;
  /** null = no score available (shown as "Unavailable", never 0). */
  overallScore: number | null;
  ruleSetVersion: string | null;
  createdAt: string;
}

/** `rangeDays` is turned into `from`/`to` by the API function (kept here so the request key stays stable). */
export interface AmHistoryParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  status?: string;
  type?: string;
  rangeDays?: number;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
}

// ---- Snapshot: GET websites/{id}/audit-history/{snapshotId}[/issues|/pages|/recommendations] ----

export interface AmScores {
  overall: number | null;
  technical: number | null;
  content: number | null;
  accessibility: number | null;
  performance: number | null;
}

export interface AmCategoryCount {
  category: string;
  count: number;
}

export interface AmLifecycleEvent {
  id: string;
  websiteId: string;
  fingerprint: string;
  findingId: string;
  ruleCode: string;
  pageUrl: string | null;
  previousClassification: AmClassification | null;
  newClassification: AmClassification;
  previousReviewStatus: AmReviewStatus | null;
  newReviewStatus: AmReviewStatus;
  firstDetectedAt: string;
  lastDetectedAt: string;
  resolvedAt: string | null;
  reappearedAt: string | null;
  crawlJobId: string | null;
  changedBy: string | null;
  createdAt: string;
}

export interface AmSnapshotDetail {
  audit: AmHistoryItem;
  severity: AmSeverityCounts;
  scores: AmScores;
  categories: AmCategoryCount[];
  /** Free-form JSON stored with the snapshot; shown as key/value pairs when it is an object. */
  summary: Record<string, unknown> | null;
  /** Stored execution metrics: pagesDiscovered, pagesSkipped, pagesFailed, requestedAt, durationSeconds, stoppedEarlyNote. */
  execution: AmExecution | null;
  activity: AmLifecycleEvent[];
  dataState: AmDataState;
}

export interface AmExecution {
  pagesDiscovered?: number;
  pagesSkipped?: number;
  pagesFailed?: number;
  // FE-CRAWL-LIMIT-001 (optional, Task 1 backend)
  duplicates?: number;
  skippedByPlanLimit?: number;
  pageLimit?: number | null;
  requestedAt?: string;
  durationSeconds?: number | null;
  stoppedEarlyNote?: string | null;
}

export interface AmSnapshotIssue {
  findingId: string;
  fingerprint: string;
  ruleCode: string;
  ruleVersion: string | null;
  category: string | null;
  severity: AmSeverity;
  pageUrl: string | null;
  description: string | null;
}

export interface AmSnapshotPage {
  url: string;
  status: string;
  statusCode: number | null;
  title: string | null;
  depth: number;
  fetchedAt: string | null;
  finalUrl: string | null;
  skippedReason: string | null;
}

export interface AmSnapshotRecommendation {
  id: string;
  ruleCode: string;
  fixType: string | null;
  confidenceBand: string | null;
  status: string;
  generatedAt: string;
}

export interface AmListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  severity?: string;
  category?: string;
}

// ---- Comparison: POST audit-history/compare, GET audit-history/comparisons[/{id}] ----

export interface AmCompareRequest {
  fromSnapshotId: string;
  toSnapshotId: string;
}

export interface AmComparisonTotals {
  fromTotal: number;
  toTotal: number;
  new: number;
  resolved: number;
  persistent: number;
  regressed: number;
}

/** `metric` is overall, technical, content, accessibility or performance. */
export interface AmScoreDifference {
  metric: string;
  from: number | null;
  to: number | null;
  delta: number | null;
}

export interface AmCategoryDifference {
  category: string;
  from: number;
  to: number;
  delta: number;
}

export interface AmPageChange {
  url: string;
  /** Added | Removed | StatusChanged | ContentChanged. */
  change: string;
}

export interface AmPageChangeSummary {
  added: number;
  removed: number;
  statusChanged: number;
  contentChanged: number;
  truncated: boolean;
  items: AmPageChange[];
}

export interface AmComparedIssue {
  fingerprint: string;
  ruleCode: string;
  category: string | null;
  severity: AmSeverity;
  pageUrl: string | null;
  classification: AmClassification;
  /** GAP-05: the code that owns this check today (differs from ruleCode when the issue was recorded under a superseded code). */
  ownerRuleCode?: string;
}

export interface AmComparisonResult {
  websiteId: string;
  fromSnapshotId: string;
  toSnapshotId: string;
  fromRuleSetVersion: string | null;
  toRuleSetVersion: string | null;
  ruleSetVersionsDiffer: boolean;
  /** Explains a rule-set difference or missing history; null when the comparison is clean. */
  warning: string | null;
  dataState: AmDataState;
  totals: AmComparisonTotals;
  scoreDifferences: AmScoreDifference[];
  categoryDifferences: AmCategoryDifference[];
  pageChanges: AmPageChangeSummary;
  issues: AmComparedIssue[];
}

export interface AmComparison {
  id: string;
  createdAt: string;
  comparison: AmComparisonResult;
}

export interface AmComparisonListItem {
  id: string;
  websiteId: string;
  fromSnapshotId: string;
  toSnapshotId: string;
  ruleSetVersionsDiffer: boolean;
  new: number;
  resolved: number;
  persistent: number;
  regressed: number;
  scoreDelta: number | null;
  createdAt: string;
}

export interface AmPagedParams {
  pageNumber: number;
  pageSize: number;
}

// ---- Issue lifecycle: GET websites/{id}/issues/lifecycle, .../{findingId}/history, PATCH .../{findingId}/review-status ----

export interface AmLifecycleItem {
  findingId: string;
  fingerprint: string;
  ruleCode: string;
  pageUrl: string | null;
  classification: AmClassification;
  reviewStatus: AmReviewStatus;
  firstDetectedAt: string;
  lastDetectedAt: string;
  resolvedAt: string | null;
  reappearedAt: string | null;
  lastCrawlJobId: string | null;
  /** Design gap 6: the current finding's severity label (High/Medium/Low) and category; null for an issue without a current finding. */
  severity?: string | null;
  category?: string | null;
}

/** Design gap 6: sort fields the lifecycle endpoint accepts. */
export type AmLifecycleSort = 'lastDetected' | 'firstDetected' | 'ruleCode' | 'classification' | 'severity';

export interface AmLifecycleParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  classification?: string;
  reviewStatus?: string;
  // Design gap 6
  severity?: string;
  category?: string;
  /** Last detected within this many days (sent as from/to). */
  rangeDays?: number;
  sortBy?: AmLifecycleSort;
  sortDirection?: 'asc' | 'desc';
}

/** Design gap 6: a CSV produced by the backend. */
export interface AmExportResult {
  blob: Blob;
  filename: string;
}
