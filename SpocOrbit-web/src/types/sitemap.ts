// FE-ON-008 / DG-ON-008: Sitemap & Indexability Validation. Mirrors SitemapsController / Application/Models/Sitemap/SitemapModels.cs (BE-ON-008).
// Camel-case JSON with string enums. The backend omits null fields, so every nullable value is optional. An audit id is a crawl job id.
import type { OnPageTabStatus } from './issueStatus';

/** Run status while queued/running, else the last run's result. `NotEvaluated` = never validated. */
export type SmProcessingStatus = 'NotEvaluated' | 'Pending' | 'Running' | 'Completed' | 'CompletedWithErrors' | 'Failed' | 'Skipped';
export type SmSeverity = 'Error' | 'Warning' | 'Info';
export type SmFileType = 'Sitemap' | 'SitemapIndex';
/** Files: Valid / Warning / Invalid / Failed. URLs: Valid / Warning / Invalid. */
export type SmValidationStatus = 'Valid' | 'Warning' | 'Invalid' | 'Failed';
export type SmIndexability = 'Indexable' | 'Noindex' | 'Unknown';
export type SmCanonicalMatch = 'Match' | 'Conflict' | 'Unavailable';
/** `Unavailable` = the audit has no crawl data, so the crawl-based counts are null (not zero). */
export type SmComparisonState = 'Available' | 'Unavailable' | 'NotEvaluated';
export type SmTabKey = 'sitemaps' | 'urls' | 'issues' | 'indexability';

/** 202 from POST validate; `alreadyInProgress` when a run was already queued or running. */
export interface SmRunResult {
  auditId: string;
  runId: string;
  status: string;
  message: string;
  alreadyInProgress: boolean;
}

export interface SmSummary {
  websiteId: string;
  auditId: string;
  processingStatus: SmProcessingStatus;
  lastProcessedAt?: string | null;
  ruleSetVersion?: string | null;
  sitemapCount: number;
  sitemapIndexCount: number;
  sitemapFileCount: number;
  totalSitemapUrls: number;
  validUrls: number;
  warningUrls: number;
  errorUrls: number;
  /** Null (not zero) while the comparison is unavailable. */
  matchedCrawlCount?: number | null;
  sitemapOnlyCount?: number | null;
  crawlOnlyCount?: number | null;
  comparisonState: SmComparisonState;
  /** Sum of the affected URLs of all rules. */
  issueCount: number;
  failedRules: string[];
}

export interface SmComparison {
  websiteId: string;
  auditId: string;
  state: SmComparisonState;
  processedAt?: string | null;
  totalSitemapUrls: number;
  validUrls: number;
  warningUrls: number;
  errorUrls: number;
  matchedWithCrawl?: number | null;
  sitemapOnly?: number | null;
  crawlOnly?: number | null;
  canonicalConflicts?: number | null;
  noindexUrls?: number | null;
}

export interface SmSitemap {
  id: string;
  sitemapUrl: string;
  sitemapType: SmFileType;
  parentSitemapId?: string | null;
  parentSitemapUrl?: string | null;
  urlCount: number;
  validationStatus: SmValidationStatus;
  lastModified?: string | null;
  fileSizeBytes?: number | null;
  discoverySource?: string | null;
}

/**
 * Design gap 7: GET .../sitemaps/{id}/source. The XML as downloaded during the audit, cut at the server's limit (`truncated`). `available` is
 * false when nothing was stored; `unavailableReason` then says why.
 */
export interface SmSitemapSource {
  sitemapId: string;
  sitemapUrl: string;
  available: boolean;
  content: string | null;
  truncated: boolean;
  storedChars: number | null;
  fileSizeBytes: number | null;
  contentType: string | null;
  unavailableReason: string | null;
}

export interface SmSitemapDetail {
  id: string;
  websiteId: string;
  auditId: string;
  sitemapUrl: string;
  sitemapType: SmFileType;
  parentSitemapId?: string | null;
  parentSitemapUrl?: string | null;
  validationStatus: SmValidationStatus;
  processingStatus: string;
  httpStatusCode?: number | null;
  contentType?: string | null;
  fileSizeBytes?: number | null;
  lastModified?: string | null;
  discoverySource?: string | null;
  discoveredAt?: string | null;
  processedAt?: string | null;
  totalUrls: number;
  validUrls: number;
  warningCount: number;
  errorCount: number;
  errorMessage?: string | null;
}

export interface SmUrl {
  id: string;
  sitemapId: string;
  url: string;
  normalizedUrl?: string | null;
  validationStatus: SmValidationStatus;
  indexabilityStatus: SmIndexability;
  canonicalUrl?: string | null;
  canonicalMatchStatus?: SmCanonicalMatch | null;
  crawlStatusCode?: number | null;
  /** Null = unknown (no crawl data). */
  isFoundInCrawl?: boolean | null;
  lastCrawledAt?: string | null;
  issueCount: number;
  validationMessage?: string | null;
  lastModified?: string | null;
  changeFrequency?: string | null;
  priority?: number | null;
}

export interface SmIssue {
  id: string;
  ruleCode: string;
  ruleName: string;
  severity: SmSeverity;
  ruleVersion: string;
  affectedUrls: number;
  sampleEvidence?: string | null;
  recommendation: string;
  firstDetectedAt?: string | null;
  lastDetectedAt?: string | null;
  /** GAP-24: the rule's unified status or this audit's IgnoredThisRun; 'Resolved' when no URL is affected. */
  status: OnPageTabStatus;
}

export interface SmAffected {
  url: string;
  normalizedUrl?: string | null;
  sitemapUrl: string;
  sitemapId?: string | null;
  evidence: string;
}

/** `affectedUrls` holds the first affected URLs as one array (not paged); `totalAffected` is the real count. */
export interface SmIssueDetail {
  issue: SmIssue;
  auditId: string;
  description: string;
  sitemapUrl?: string | null;
  /** The XML error message or the URL comparison evidence of the first affected URL. */
  evidence?: string | null;
  recommendation: string;
  totalAffected: number;
  affectedUrls: SmAffected[];
  auditedAt?: string | null;
}

/** Filters of the list endpoints; `pageNumber` is sent as `page`. Each endpoint accepts only its own subset. */
export interface SmListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  type?: string;
  status?: string;
  discovery?: string;
  severity?: string;
  ruleCode?: string;
  indexability?: string;
  canonicalStatus?: string;
  /** 'true' | 'false' */
  foundInCrawl?: string;
}

/** GAP-06: CSV export scopes. `urls` is one sitemap file's URLs (`sitemapId`), as the URL tabs show them. */
export type SmExportScope = 'issues' | 'urls';

export interface SmExportParams extends Omit<SmListParams, 'pageNumber' | 'pageSize'> {
  scope: SmExportScope;
  sitemapId?: string;
}

export interface SmExportResult {
  blob: Blob;
  filename: string;
}
