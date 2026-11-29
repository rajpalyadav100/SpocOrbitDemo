// DG-ON-012 / FE-ON-012-F1: Page Performance & Core Web Vitals.
// Hand-copied from the BE-ON-012-F1 contract as assumed in DG-ON-012-FE-NOTES.md. The rating is always the server's: the browser never scores or re-rates a value.

export type PerfDevice = 'Mobile' | 'Desktop';
export type PerfMeasurement = 'Lab' | 'Field';
export type PerfRating = 'Good' | 'NeedsImprovement' | 'Poor';
export type PerfCwvName = 'LCP' | 'INP' | 'CLS';
/** DG-ON-012: TBT (Total Blocking Time) is Lab only: the lab proxy for INP, which Lighthouse cannot measure. */
export type PerfMetricName = 'Score' | 'LCP' | 'INP' | 'CLS' | 'FCP' | 'TTFB' | 'SpeedIndex' | 'TBT';
export type PerfAuditStatus = 'Queued' | 'Running' | 'Completed' | 'Partial' | 'Failed';
export type PerfPriority = 'High' | 'Medium' | 'Low';
export type PerfRecStatus = 'Pending' | 'InReview' | 'Approved' | 'Dismissed' | 'Completed';
export type PerfRecMetric = PerfCwvName | 'Other';
export type PerfReportType = 'PagePerformance' | 'CoreWebVitals' | 'PageWisePerformance' | 'ImprovementRecommendations';
export type PerfReportFormat = 'Pdf' | 'Xlsx' | 'Csv';
export type PerfFrequency = 'Manual' | 'Daily' | 'Weekly' | 'Monthly';

/** One measurement. `value` is null when the provider returned nothing: it is shown as "Unavailable", never as 0. */
export interface PerfMetric {
  name: PerfMetricName;
  value: number | null;
  unit: string | null;
  rating: PerfRating | null;
  source: string | null;
  device: PerfDevice | null;
  measurementType: PerfMeasurement | null;
  measuredAt: string | null;
  unavailableReason: string | null;
}

export interface PerfAudit {
  id: string;
  status: PerfAuditStatus;
  device: PerfDevice | 'Both';
  requestedAt: string;
  completedAt: string | null;
  /** 0-100 while running, from the server. */
  progressPercent: number | null;
  pagesAnalyzed: number | null;
  failureReason: string | null;
}

export interface PerfTrendPoint { at: string; value: number | null }

/** One series is one device + measurement type + source, so incompatible measurements are never drawn as one line. */
export interface PerfTrendSeries {
  key: string;
  label: string;
  device: PerfDevice | null;
  measurementType: PerfMeasurement | null;
  source: string | null;
  unit: string | null;
  points: PerfTrendPoint[];
}

export interface PerfOverview {
  auditId: string | null;
  website: { verified: boolean; statusLabel: string };
  score: PerfMetric;
  lcp: PerfMetric;
  inp: PerfMetric;
  cls: PerfMetric;
  scoreTrend: PerfTrendSeries[];
  /** Current LCP / INP / CLS per device and measurement source. */
  cwvComparison: PerfMetric[];
  byDevice: Array<{ device: PerfDevice; score: number | null; pages: number }>;
  bySource: Array<{ source: string; measurementType: PerfMeasurement; pages: number; percent: number }>;
  insights: Array<{ severity: 'Info' | 'Warning' | 'Success'; text: string }>;
  /** True when the provider answered only partly. */
  partial: boolean;
  canRunAudit: boolean;
  canGenerateReport: boolean;
  scheduleSupported: boolean;
  fixPlanSupported: boolean;
}

/** Wire shape of GET performance/overview (PerformanceOverviewDto). `getPerformanceOverview` maps it to `PerfOverview`. */
export interface PerfOverviewDto {
  websiteId: string;
  auditId: string | null;
  status: string;
  provider: string | null;
  lastMeasuredAt: string | null;
  isStale: boolean;
  providerConfigured: boolean;
  pagesMeasured: number;
  averageScoreMobile: number | null;
  averageScoreDesktop: number | null;
  metrics: Array<{
    measurementType: string; device: string; metricCode: string; unit: string | null;
    average: number | null; samples: number; good: number; needsImprovement: number; poor: number;
  }>;
  trend: Array<{ auditId: string; measuredAt: string; device: string; averageScore: number | null }>;
  openIssues: number;
  recommendations: number;
}

/** Wire shapes of the page endpoints (PerformanceMetricDto, PerformancePageListItemDto, PerformancePageDetailDto, PerformanceIssueDto). Mapped in `performanceApi.ts`. */
export interface PerfMetricDto {
  metricCode: string; metricName: string; measurementType: string; device: string; value: number | null; unit: string | null;
  rating: string | null; source: string; sourceVersion: string | null; measuredAt: string | null; isStale: boolean; available: boolean;
}
export interface PerfPageListItemDto {
  pageId: string; pageUrl: string; auditId: string; device: string; measurementType: string; source: string; measuredAt: string; isStale: boolean;
  score: number | null; lcp: number | null; inp: number | null; cls: number | null; rating: string | null;
}
export interface PerfPageDetailDto {
  pageId: string; pageUrl: string; auditId: string | null; lastMeasuredAt: string | null; isStale: boolean;
  metrics: PerfMetricDto[]; issueCount: number; recommendationCount: number;
}
export interface PerfIssueDto {
  id: string; auditId: string; pageId: string; pageUrl: string; device: string; ruleCode: string; title: string; kind: string; metric: string | null;
  severity: string; source: string; evidence: string | null; estimatedSavingsMs: number | null; estimatedSavingsBytes: number | null; detectedAt: string;
}

export interface PerfPageRow {
  pageId: string;
  url: string;
  title: string | null;
  score: PerfMetric;
  lcp: PerfMetric;
  inp: PerfMetric;
  cls: PerfMetric;
  source: string | null;
  measurementType: PerfMeasurement | null;
  device: PerfDevice | null;
  measuredAt: string | null;
  status: PerfRating | null;
}

export interface PerfPageListParams {
  auditId?: string;
  search?: string;
  device?: PerfDevice;
  source?: string;
  measurementType?: PerfMeasurement;
  status?: PerfRating;
  metric?: PerfCwvName;
  sort?: 'score' | 'measuredAt';
  direction?: 'asc' | 'desc';
  pageNumber?: number;
  pageSize?: number;
}

export interface PerfPagedPages {
  items: PerfPageRow[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  /** Sources the provider returned, for the Source filter. */
  sources: string[];
}

export interface PerfCwvParams {
  auditId?: string;
  pageId?: string;
  device?: PerfDevice;
  measurementType?: PerfMeasurement;
  from?: string;
  to?: string;
}

export interface PerfCwv {
  cards: Record<PerfCwvName, PerfMetric>;
  trends: Record<PerfCwvName, PerfTrendSeries[]>;
}

export interface PerfPageDetail {
  pageId: string;
  url: string;
  title: string | null;
  metaDescription: string | null;
  score: PerfMetric;
  lcp: PerfMetric;
  inp: PerfMetric;
  cls: PerfMetric;
  /** Total Blocking Time (Lab), shown beside INP as its lab proxy. */
  tbt: PerfMetric;
  device: PerfDevice | null;
  source: string | null;
  measurementType: PerfMeasurement | null;
  measuredAt: string | null;
  trend: PerfTrendSeries[];
  issueCount: number;
  recommendationCount: number;
}

export interface PerfIssue {
  id: string;
  title: string;
  relatedMetric: PerfMetricName | 'Other';
  priority: PerfPriority;
  evidence: string | null;
  recommendation: string | null;
  status: string;
  /** Raw provider evidence for the issue details dialog. */
  providerEvidence: string | null;
}

export interface PerfHistoryRow {
  auditId: string;
  auditedAt: string;
  score: PerfMetric;
  lcp: PerfMetric;
  inp: PerfMetric;
  cls: PerfMetric;
  device: PerfDevice | null;
  source: string | null;
  measurementType: PerfMeasurement | null;
  status: PerfAuditStatus;
}

export interface PerfRecommendation {
  id: string;
  pageId: string;
  pageUrl: string;
  title: string;
  description: string;
  why: string | null;
  metric: PerfRecMetric;
  priority: PerfPriority;
  impact: PerfPriority;
  effort: PerfPriority;
  expectedGainMin: number | null;
  expectedGainMax: number | null;
  evidence: string | null;
  implementationGuidance: string | null;
  source: 'Rule' | 'AI';
  status: PerfRecStatus;
  createdAt: string;
}

export interface PerfRecListParams {
  auditId?: string;
  pageId?: string;
  metric?: PerfRecMetric;
  pageNumber?: number;
  pageSize?: number;
}

export interface PerfPagedRecs {
  items: PerfRecommendation[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  /** Tab counts the server actually returned. The backend gives only the filtered total, so only the active tab has one; others are absent, never 0. */
  counts: Partial<Record<'All' | PerfRecMetric, number>>;
}

export interface PerfAiGuidance {
  explanation: string;
  steps: string[];
  codeExamples: Array<{ language: string; code: string }>;
  resources: Array<{ title: string; url: string }>;
  expectedImpact: string | null;
  /** Null when the backend does not return a generation time. */
  generatedAt: string | null;
}

/** Wire shape of PerformanceRecommendationDto. `listPerformanceRecommendations` maps it to `PerfRecommendation`. */
export interface PerfRecommendationDto {
  id: string; websiteId: string; auditId: string; pageId: string; pageUrl: string; issueId: string | null;
  metric: string | null; category: string; ruleCode: string; title: string; description: string; suggestedAction: string;
  priority: string; effort: string; estimatedSavingsMs: number | null; estimatedSavingsBytes: number | null; expectedImpactNote: string;
  source: string; status: string; createdAt: string; updatedAt: string;
}

/** Wire shape of POST recommendations/{id}/explain (PerformanceExplainDto). */
export interface PerfExplainDto {
  recommendationId: string;
  explanation: { explanation: string; approach: string | null; steps: string[] | null; codeExample: string | null; expectedImpact: string | null; resources: Array<{ title: string; url: string }> | null };
  isAiSuggestion: boolean; reused: boolean; creditsUsed: number; notice: string;
}

export interface PerfSettings {
  enabled: boolean;
  recommendationsEnabled: boolean;
  defaultDevice: PerfDevice | 'Both';
  defaultPageScope: 'All' | 'Selected';
  defaultFrequency: PerfFrequency;
  allowedFrequencies: PerfFrequency[];
  crawlLimitPerRun: number;
  crawlLimitMax: number | null;
  retentionDays: number;
  retentionMaxDays: number | null;
  emailOnComplete: boolean;
  /** Provider status and quota are display-only; no key or secret is ever returned. */
  provider: { name: string; status: 'Connected' | 'Unavailable' | 'NotConfigured'; quotaUsed: number | null; quotaLimit: number | null; quotaResetsAt: string | null };
  canEdit: boolean;
}

export interface PerfSchedule {
  supported: boolean;
  enabled: boolean;
  frequency: PerfFrequency;
  allowedFrequencies: PerfFrequency[];
  /** 0 = Sunday ... 6 = Saturday. */
  dayOfWeek: number;
  /** "HH:mm". */
  time: string;
  timezone: string;
  pageScope: 'All' | 'Selected';
  pageId: string | null;
  reportType: PerfReportType;
  recipients: string[];
  maxRecipients: number | null;
  includeCwvSummary: boolean;
  includePageDetails: boolean;
  nextRunAt: string | null;
  lastRunAt: string | null;
  auditLimit: { used: number | null; limit: number | null };
  canEdit: boolean;
}

export interface PerfReport {
  id: string;
  name: string;
  createdAt: string;
  type: PerfReportType;
  format: PerfReportFormat;
  status: 'Queued' | 'Ready' | 'Failed';
}

export interface PerfReportList {
  items: PerfReport[];
  reportTypes: PerfReportType[];
  formats: PerfReportFormat[];
  canGenerate: boolean;
  canDownload: boolean;
  /** False when the backend has no performance report endpoint yet (404). Treated as supported when absent. */
  supported?: boolean;
}

export interface PerfReportRequest {
  reportType: PerfReportType;
  auditId?: string;
  from?: string;
  to?: string;
  pageId?: string;
  includeCoreWebVitals: boolean;
  includePageMetrics: boolean;
  includeIssuesAndRecommendations: boolean;
  format: PerfReportFormat;
}
