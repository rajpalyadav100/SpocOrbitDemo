export type A11ySeverity = 'Info' | 'Warning' | 'Error';
export type A11yImpact = 'Minor' | 'Moderate' | 'Serious' | 'Critical';
export type FindingStatus = 'Open' | 'Resolved' | 'Ignored';
export type A11yReviewType = 'Automated' | 'NeedsReview';

export interface A11yFinding {
  id: string;
  axeRuleId: string;
  platformRuleCode: string;
  impact: A11yImpact | null;
  severity: A11ySeverity;
  url: string;
  selector: string | null;
  evidence: string | null;
  description: string;
  helpUrl: string | null;
  needsManualReview: boolean;
  status: FindingStatus;
  firstSeenAt: string;
  lastSeenAt: string;
  /** BE-A11Y-001: 'NeedsReview' results must be confirmed by a person; never counted as automated issues. */
  reviewType: A11yReviewType;
  /** Total affected elements on the page (the selector/evidence above is the first one). */
  elementCount: number;
}

export interface A11yFindingSummary {
  total: number;
  errors: number;
  warnings: number;
  infos: number;
  needsManualReview: number;
}

export interface A11yFindingsResponse {
  summary: A11yFindingSummary;
  findings: A11yFinding[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface A11yFilters {
  severity?: A11ySeverity;
  status?: FindingStatus;
  needsManualReview?: boolean;
  reviewType?: A11yReviewType;
  crawlJobId?: string;
  ruleCode?: string;
  url?: string;
  wcagLevel?: A11yWcagLevel;
  principle?: A11yPrinciple;
  /** e.g. 'severity', '-detectedAt'. Keys: severity, url, elementCount, ruleCode, detectedAt. */
  sort?: string;
  page?: number;
  pageSize?: number;
}

// ---- DG-A11Y-001 FE (BE-A11Y-001 APIs 1, 3, 4, 5) ----

export type A11yWcagLevel = 'A' | 'AA' | 'AAA' | 'BestPractice';
export type A11yPrinciple = 'Perceivable' | 'Operable' | 'Understandable' | 'Robust';
export type A11yPageStatus =
  | 'NotScanned' | 'Scanned' | 'Failed' | 'SkippedNotEntitled' | 'SkippedUnverified'
  | 'SkippedNotHtml' | 'SkippedPageError' | 'SkippedDisabled';

export interface A11ySummary {
  websiteId: string;
  crawlJobId: string | null;
  scannedAtUtc: string | null;
  axeVersion: string | null;
  entitlement: { enabled: boolean; upgradeFeatureCode: string | null };
  pagesScanned: number;
  pagesFailed: number;
  pagesSkipped: number;
  automatedIssueCount: number;
  needsReviewCount: number;
  affectedElementCount: number;
  bySeverity: Record<string, number>;
  byPrinciple: Record<string, number>;
  byWcagLevel: Record<string, number>;
  topRules: Array<{ ruleCode: string; title: string; findingCount: number; elementCount: number }>;
  disclaimer: string;
}

export interface A11yRule {
  ruleCode: string;
  axeRuleIds: string[];
  title: string;
  description: string;
  wcagCriteria: string[];
  wcagLevel: A11yWcagLevel | null;
  principle: A11yPrinciple | null;
  isBestPractice: boolean;
  alwaysManualReview: boolean;
  isEnabled: boolean;
  helpUrl: string | null;
}

export interface A11yAffectedElement {
  target: string[];
  html: string;
  failureSummary: string | null;
}

export interface A11yFindingDetail {
  findingId: string;
  websiteId: string;
  crawlJobId: string | null;
  url: string;
  severity: A11ySeverity;
  reviewType: A11yReviewType;
  status: FindingStatus;
  rule: Pick<A11yRule, 'ruleCode' | 'title' | 'description' | 'wcagCriteria' | 'wcagLevel' | 'principle' | 'isBestPractice'> & { axeRuleId: string };
  elementCount: number;
  elementsTruncated: boolean;
  elements: A11yAffectedElement[];
  axeVersion: string | null;
  detectedAtUtc: string;
  guidance: {
    helpUrl: string | null;
    wcagLinks: Array<{ criterion: string; title: string; url: string }>;
    fixGuidanceKey: string | null;
    fixCenterAvailable: boolean;
  };
  disclaimer: string;
}

export interface A11yScannedPage {
  crawlPageId: string;
  url: string;
  a11yStatus: A11yPageStatus;
  durationMs: number | null;
  automatedIssueCount: number;
  needsReviewCount: number;
  errorCode: string | null;
  scannedAtUtc: string | null;
}

export interface A11yScannedPagesResponse {
  items: A11yScannedPage[];
  page: number;
  pageSize: number;
  totalCount: number;
}
