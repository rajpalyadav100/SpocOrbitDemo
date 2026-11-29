export type ProblemSource = 'Seo' | 'Accessibility';
export type ProblemSeverity = 'Info' | 'Warning' | 'Error';
export type ProblemDashboardStatus = 'New' | 'Confirmed' | 'Regressed' | 'Resolved' | 'Ignored';
export type FindingStatus = 'Open' | 'Resolved' | 'Ignored';
export type ProblemChangeStatus = 'Baseline' | 'New' | 'Unchanged' | 'Regressed' | 'Resolved' | 'NotRechecked';

export interface Problem {
  id: string;
  source: ProblemSource;
  websiteId: string;
  websiteName: string;
  ruleCode: string;
  category: string;
  severity: ProblemSeverity;
  url: string;
  description: string;
  status: FindingStatus;
  problemStatus: ProblemDashboardStatus;
  firstSeenAt: string;
  lastSeenAt: string;
  /** BE-PROB-001: null until the website's latest crawl has been classified. */
  changeStatus?: ProblemChangeStatus | null;
  reviewType?: 'Automated' | 'NeedsReview';
  occurrences?: number;
  consecutiveCrawls?: number;
}

export interface ProblemDetail extends Problem, ProblemDetailExtras {
  evidence: string | null;
  selector: string | null;
  helpUrl: string | null;
  impact: string | null;
  needsManualReview: boolean;
}

export interface ProblemSummary {
  total: number;
  new: number;
  confirmed: number;
  regressed: number;
  resolved: number;
  ignored: number;
  errors: number;
  warnings: number;
  infos: number;
  /** BE-FIX-002: problems that passed a verification (workflow Resolved). */
  verifiedFixedCount: number;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNext: boolean;
  hasPrevious: boolean;
}

export interface ProblemDashboardResponse {
  summary: ProblemSummary;
  page: PagedResult<Problem>;
  /** True when totalCount stopped at the 10,000 cap. */
  totalCountCapped?: boolean;
}

export interface ProblemFilters {
  websiteId?: string;
  source?: ProblemSource;
  category?: string;
  severity?: ProblemSeverity;
  status?: ProblemDashboardStatus;
  search?: string;
  // BE-PROB-001: comma-separated multi-value filters and sorting.
  websiteIds?: string;
  sources?: string;
  severities?: string;
  changes?: string;
  workflowStatuses?: string;
  ruleCodes?: string;
  reviewType?: 'Automated' | 'NeedsReview';
  sort?: string;
  page?: number;
  pageSize?: number;
}

export interface ProblemHistoryPoint {
  crawlJobId: string;
  completedAt: string;
  detected: 'Detected' | 'NotDetected' | 'NotChecked';
}

export interface ProblemGuidance {
  links: { title: string; url: string }[];
  fixGuidanceKey: string | null;
  fixCenterAvailable: boolean;
}

/** BE-PROB-001 additions to the detail response (all optional so older payloads still type-check). */
export interface ProblemDetailExtras {
  changeExplanation?: string | null;
  isCurrent?: boolean;
  rule?: { ruleCode: string; title: string; description: string; tags: string[] } | null;
  evidenceType?: 'seo.v1' | 'a11y.v1' | null;
  evidenceJson?: string | null;
  history?: ProblemHistoryPoint[] | null;
  guidance?: ProblemGuidance | null;
  disclaimer?: string | null;
}

export interface WebsiteProblemCount {
  websiteId: string;
  websiteName: string;
  errors: number;
  warnings: number;
  total: number;
}

export interface ProblemOverview {
  currentProblemCount: number;
  bySeverity: Record<string, number>;
  byCategory: Record<string, number>;
  byChange: Record<string, number>;
  needsReviewCount: number;
  /** BE-FIX-002: problems that passed a verification (workflow Resolved); absent on older servers. */
  verifiedFixedCount?: number;
  topWebsites: WebsiteProblemCount[];
  websitesWithProblems: number;
  websitesScanned: number;
  websitesNeverScanned: number;
  lastScanCompletedAt: string | null;
  disclaimers: string[];
  generatedAt: string;
}

export interface ProblemFilterOptions {
  websites: { websiteId: string; name: string; isArchived: boolean }[];
  categories: { value: string; label: string }[];
  severities: { value: string; label: string }[];
  changeStatuses: { value: string; label: string }[];
  statuses: { value: string; label: string }[];
  rules: { ruleCode: string; title: string; category: string }[];
}
