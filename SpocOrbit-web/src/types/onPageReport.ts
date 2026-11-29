// DG-ON-014 (FE, Flow 1): On-Page SEO reports. Copied from the backend contract (`SpocOrbit.Platform.Application/Models/OnPageReports/OnPageReportModels.cs`,
// `OnPageReportsController`). Edit this file and `api/onPageReportApi.ts` together with the backend.

export type OprStatus = 'Queued' | 'Processing' | 'Finalizing' | 'Completed' | 'Failed' | 'Cancelled';
export type OprFormat = 'Pdf' | 'Csv';
export type OprSectionKey = 'summary' | 'technicalIssues' | 'metadata' | 'content' | 'links' | 'sitemap' | 'performance';
/** A section can be fully present, partly present (cut or noted) or missing; missing values are never shown as 0. */
export type OprSectionStatus = 'Available' | 'Partial' | 'Unavailable';

// ---- GET reports/types, GET reports/configuration ----

export interface OprReportType {
  /** FullOnPage, Custom, TechnicalIssues, Metadata, Content, Links, Sitemap, Performance, DetailedPageIssues. */
  type: string;
  name: string;
  description: string;
  sections: OprSectionKey[];
  defaultSections: OprSectionKey[];
  formats: OprFormat[];
}

export interface OprConfiguration {
  /** Entitlement: false means the organization cannot generate On-Page reports. */
  entitled: boolean;
  sections: Array<{ key: OprSectionKey; name: string }>;
  formats: OprFormat[];
  severities: string[];
  maxSectionRows: number;
  retentionDays: number;
}

// ---- POST reports/validate, POST reports (202) ----

export interface OprReportRequest {
  websiteId: string;
  auditRunId: string;
  name: string;
  reportType: string;
  sections: OprSectionKey[];
  format: OprFormat;
  severity?: string;
  category?: string;
}

/** An invalid configuration is a 4xx error, not `valid: false`. */
export interface OprValidationResult {
  valid: boolean;
  reportType: string;
  sections: OprSectionKey[];
  format: OprFormat;
  auditRunId: string;
  crawlJobId: string;
  ruleSetVersion: string;
  warnings: string[];
}

// ---- GET reports (history), reports/{id}, reports/{id}/status ----

export interface OprReportFile {
  fileName: string;
  contentType: string;
  sizeBytes: number;
  expiresAt: string | null;
}

export interface OprReport {
  id: string;
  websiteId: string;
  name: string;
  reportType: string;
  auditRunId: string;
  format: OprFormat;
  status: OprStatus;
  progressPercent: number;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  requestedBy: string;
  requestedByName: string | null;
  sections: OprSectionKey[];
  file: OprReportFile | null;
  error: string | null;
}

export interface OprStatusInfo {
  id: string;
  status: OprStatus;
  progressPercent: number;
  requestedAt: string;
  startedAt: string | null;
  completedAt: string | null;
  error: string | null;
  attempts: number;
  history: Array<{ status: OprStatus; at: string; note: string | null }>;
  estimatedSeconds?: number | null;
}

export interface OprListParams {
  pageNumber: number;
  pageSize: number;
  websiteId?: string;
  search?: string;
  reportType?: string;
  status?: string;
  rangeDays?: number;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
}

// ---- GET reports/{id}/preview (whole data model), reports/{id}/sections/{key} (one section; not paged, no filters) ----

export interface OprIssueRow { ruleCode: string; title: string; category: string; severity: string; affectedPages: number; evidence: string | null; recommendation: string }

export interface OprSummaryData {
  websiteName: string;
  websiteUrl: string;
  auditRunId: string;
  auditDate: string;
  crawlScope: string;
  pagesCrawled: number;
  // FE-CRAWL-LIMIT-001 (optional, Task 1 backend): this audit's unique fetched pages and the plan limit applied.
  pagesFetched?: number;
  pageLimit?: number | null;
  totalIssues: number;
  severity: { critical: number; high: number; medium: number; low: number };
  overallScore: number | null;
  previousOverallScore?: number | null;
  /** Points gained or lost against the previous audit; null for the first audit. */
  scoreChange?: number | null;
  previousAuditRunId?: string | null;
  sectionScores?: Array<{ section: OprSectionKey; name: string; score: number | null; basis: string }> | null;
  scoreMethod?: string | null;
  categoryScores: Array<{ category: string; score: number | null; issueCount: number }>;
  keyRecommendations: Array<{ ruleCode: string; fixType: string | null; confidence: string | null }>;
  limitations: string[];
}
export interface OprTechnicalIssueRow { issueId: string; ruleCode: string; title: string; description: string | null; category: string | null; severity: string; affectedPage: string | null; evidence: string | null; recommendedAction: string | null; status: string }
export interface OprMetadataData {
  pagesAnalyzed: number; pagesWithTitle: number; pagesWithMetaDescription: number; pagesWithH1: number; totalIssues: number;
  pages: Array<{ pageUrl: string; title: string | null; canonicalUrl: string | null; indexability: string; issueCount: number; metaDescription?: string | null; h1Count?: number | null; missingMetadata?: string | null }>;
  issues: OprIssueRow[];
}
export interface OprContentData {
  pagesAnalyzed: number; thinContentPages: number; contentQualityScore: number | null;
  pages: Array<{ pageUrl: string; wordCount: number | null; qualityScore: number | null; pageType: string; issueCount: number; h1Count?: number | null }>;
  issues: OprIssueRow[];
}
export interface OprLinksData {
  internalLinks: number; externalLinks: number; brokenInternalLinks: number; redirectingInternalLinks: number; orphanPageCandidates: number;
  links: OprLinkRow[];
  issues: OprIssueRow[];
  brokenExternalLinks?: number | null;
  externalLinksNotChecked?: number | null;
  brokenExternal?: OprLinkRow[] | null;
  orphanPages?: Array<{ pageUrl: string; evidence: string | null }> | null;
}
export interface OprLinkRow { sourceUrl: string; targetUrl: string; linkType: string; httpStatusCode: number | null; isBroken: boolean | null; isRedirect: boolean; finalUrl: string | null }
export interface OprSitemapData {
  sitemapCount: number; totalUrls: number; errorUrls: number; discoveryStatus: string; comparisonState: string; crawlOnlyUrls: number | null; sitemapOnlyUrls: number | null;
  sitemaps: Array<{ sitemapUrl: string; sitemapType: string; urlCount: number; validationStatus: string }>;
  issues: OprIssueRow[];
}
export interface OprPerformanceData {
  provider: string;
  unavailableMetrics: string[];
  pages: Array<{ pageUrl: string; device: string; measurementType: string; source: string; measuredAt: string; score: number | null; lcp: number | null; inp: number | null; cls: number | null; fcp?: number | null; ttfb?: number | null; speedIndex?: number | null }>;
  metricSummary?: Array<{ measurementType: string; device: string; metricCode: string; unit: string | null; average: number | null; samples: number; good: number; needsImprovement: number; poor: number }> | null;
  trend?: Array<{ auditId: string; measuredAt: string; device: string; averageScore: number | null }> | null;
  averageScoreMobile?: number | null;
  averageScoreDesktop?: number | null;
}

/** GET reports/overview: the Report Center cards. */
export interface OprOverview { totalReports: number; completed: number; inProgress: number; failed: number; cancelled: number; downloads: number }

export interface OprShareResult { sent: number; skipped: number }

export interface OprSection {
  key: OprSectionKey;
  name: string;
  status: OprSectionStatus;
  reason: string | null;
  rowCount: number;
  totalRows: number;
  /** Shape depends on `key`; null when the section is Unavailable. */
  data: unknown;
}

export interface OprAuditContext {
  auditRunId: string;
  crawlJobId: string;
  auditName: string;
  auditDate: string;
  ruleSetVersion: string;
  crawlScope: string;
  pagesCrawled: number;
}

export interface OprPreview {
  schemaVersion: number;
  reportId: string;
  name: string;
  reportType: string;
  format: OprFormat;
  websiteName: string;
  websiteUrl: string;
  audit: OprAuditContext;
  generatedAt: string;
  sections: OprSection[];
  isPartial: boolean;
}
