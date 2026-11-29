export type CrawlJobStatus = 'Pending' | 'Running' | 'Completed' | 'Failed' | 'Cancelled';
/** GAP-30: Monthly added (backend CrawlFrequency.Monthly = 3). */
export type CrawlFrequency = 'Manual' | 'Daily' | 'Weekly' | 'Monthly';

/**
 * FE-CRAWL-LIMIT-001: per-job page metrics from the Task 1 backend contract. All optional, so older payloads
 * still type-check; a missing field is "not reported" and is never derived in the UI.
 */
export interface CrawlPageMetrics {
  /** Unique pages fetched by this crawl job (authoritative; replaces `pagesCrawled` when present). */
  pagesFetched?: number;
  /** Unique URLs that were eligible to be fetched. */
  uniqueEligible?: number;
  /** Repeat discoveries of an already-known URL (never counted as fetched). */
  duplicates?: number;
  /** Eligible URLs not fetched because the plan's pages-per-website limit was reached. */
  skippedByPlanLimit?: number;
  /** Effective pages-per-website limit applied to this crawl; null = unlimited. */
  pageLimit?: number | null;
  /** Backend flag: the crawl stopped fetching because `pageLimit` was reached. */
  limitReached?: boolean;
}

export interface CrawlJob extends CrawlPageMetrics {
  id: string;
  websiteId: string;
  status: CrawlJobStatus;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  pagesCrawled: number;
  error: string | null;
  // DG-ON-002 (BE-ON-002 CrawlJobDto, additive; optional so older payloads still type-check)
  pagesDiscovered?: number;
  pagesQueued?: number;
  pagesSkipped?: number;
  pagesFailed?: number;
  cancelledAt?: string | null;
}

export interface CrawlSchedule {
  frequency: CrawlFrequency;
  enabled: boolean;
  nextRunAt: string | null;
  lastRunAt: string | null;
}

export interface CrawlStatus {
  websiteId: string;
  latestJob: CrawlJob | null;
  lastCrawlAt: string | null;
  schedule: CrawlSchedule | null;
}

// ---- DG-ON-002: Crawl & Discovery (BE-ON-002). Routes: /v1/websites/{id}/crawl/... ----

export interface CrawlSources {
  homepage: boolean;
  sitemap: boolean;
  seedUrls: boolean;
}

/** Body of POST jobs. Omitted `sources` = use the saved configuration. */
export interface StartCrawlRequest {
  sources?: CrawlSources;
}

/** Server units: seconds and bytes. */
export interface CrawlLimits {
  maxPages: number;
  maxDepth: number;
  timeLimitSeconds: number;
  maxPageSizeBytes: number;
  maxConcurrency: number;
  requestsPerHostSecond: number;
}

/** Effective, read-only policy flags reported by the backend. */
export interface CrawlPolicy {
  respectRobotsTxt: boolean;
  blockPrivateNetworks: boolean;
  preventSsrf: boolean;
  followRedirects: boolean;
}

/** GET configurations. `configurationId` is null while the website only has server defaults. */
export interface CrawlConfiguration {
  websiteId: string;
  configurationId: string | null;
  name: string;
  limits: CrawlLimits;
  sources: CrawlSources;
  seedUrls: string[];
  allowedDomains: string[];
  policy: CrawlPolicy;
  ruleSetVersion: string;
  serverMaximums: CrawlLimits;
  /** DG-ON-XXX: analyses run automatically after every completed crawl (run order). Absent on older backends. */
  postCrawlAnalyses?: PostCrawlAnalysis[];
}

/** DG-ON-XXX: On-Page analyses that can run automatically after a crawl (backend `PostCrawlModules` codes). */
export type PostCrawlAnalysis =
  | 'TechnicalSeo' | 'Metadata' | 'ContentQuality' | 'LinksImages' | 'Sitemaps' | 'StructuredData' | 'PagePerformance' | 'Recommendations';

/** GAP-08: status of one post-crawl analysis for a crawl (backend `PostCrawlModuleStatuses`). */
export type PostCrawlModuleStatus = 'Done' | 'Processing' | 'Skipped' | 'Failed' | 'Pending' | 'NotSelected';

/** GAP-08: status of a crawl's post-crawl run (backend `PostCrawlStatuses`). */
export type PostCrawlRunStatus = 'Pending' | 'Running' | 'Completed' | 'CompletedWithErrors' | 'Failed';

/** GAP-08: one module's result for a crawl. `finishedAt` is null until it ends. */
export interface CrawlPostRunModule {
  module: PostCrawlAnalysis;
  status: PostCrawlModuleStatus;
  reason: string | null;
  finishedAt: string | null;
}

/** GAP-08: GET jobs/{jobId}/post-runs. `runStatus` is null (and `modules` empty) when the crawl has no post-crawl run. */
export interface CrawlPostRuns {
  crawlJobId: string;
  runStatus: PostCrawlRunStatus | null;
  completedAt: string | null;
  modules: CrawlPostRunModule[];
}

/** PUT configurations[/{id}]. Omitted fields keep their saved value. */
export interface SaveCrawlConfigurationRequest {
  limits: CrawlLimits;
  /** Replaces the saved seed URLs (an empty array clears them). */
  seedUrls?: string[];
  /** DG-ON-XXX: replaces the automatic post-crawl analyses (an empty array turns them all off). */
  postCrawlAnalyses?: PostCrawlAnalysis[];
}

export interface CrawlCounts {
  discovered: number;
  queued: number;
  crawled: number;
  skipped: number;
  failed: number;
  // FE-CRAWL-LIMIT-001 (optional: sent by the Task 1 backend only)
  uniqueEligible?: number;
  duplicates?: number;
  skippedByPlanLimit?: number;
  /** DG-CRAWL-XXX backend name: eligible URLs not fetched because this crawl's page cap was reached. */
  skippedByLimit?: number;
}

/**
 * DG-CRAWL-XXX: why a crawl stopped. `PageLimitReached` = the plan's pages-per-website allowance;
 * `ConfiguredLimitReached` = a lower page cap from the website's crawl settings.
 */
export type CrawlStopReason = 'Completed' | 'PageLimitReached' | 'ConfiguredLimitReached' | 'TimeLimit' | 'Cancelled' | 'Failed';

/** GET jobs/{jobId}: persisted counts and backend-calculated progress. */
export interface CrawlJobDetail {
  jobId: string;
  websiteId: string;
  status: CrawlJobStatus;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  cancelledAt: string | null;
  progressPercent: number;
  counts: CrawlCounts;
  elapsedSeconds: number;
  issuesFound: number;
  ruleSetVersion: string | null;
  crawlSourceSummary: string | null;
  error: string | null;
  // FE-CRAWL-LIMIT-001
  pageLimit?: number | null;
  limitReached?: boolean;
  /** DG-CRAWL-XXX: null for crawls that ran before stop reasons were recorded. */
  stopReason?: CrawlStopReason | null;
}

/** One row of GET jobs?page=&pageSize= */
export interface CrawlHistoryItem extends CrawlPageMetrics {
  jobId: string;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  pagesDiscovered: number;
  pagesCrawled: number;
  issuesFound: number;
  status: CrawlJobStatus;
  /** Design gap 2: readable audit number from the backend ("AUD-20261112-001"); absent on an older backend. */
  auditCode?: string | null;
}

export interface CrawlHistoryPage {
  items: CrawlHistoryItem[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNext: boolean;
  hasPrevious: boolean;
}

/** A discovered/crawled snapshot taken from the job-detail poll (the backend has no time-series endpoint). */
export interface CrawlProgressPoint {
  at: string;
  discovered: number;
  crawled: number;
}

export type IndexabilityKey = 'Indexable' | 'Noindex' | 'Nofollow' | 'Other';

export interface CrawlIndexabilityCount {
  category: IndexabilityKey;
  count: number;
  description: string;
}
