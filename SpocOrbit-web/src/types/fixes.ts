export type FixKind = 'CodeSnippet' | 'ContentSuggestion' | 'ManualGuidance';
export type FixConfidence = 'Low' | 'Medium' | 'High';
export type FixReviewStatus = 'Suggested' | 'MarkedForReview' | 'Dismissed';
export type FixAuditAction = 'Generated' | 'Viewed' | 'Copied' | 'MarkedForReview' | 'Dismissed';

export interface FixRecommendation extends FixRecommendationDetails {
  id: string;
  websiteId: string;
  source: 'Seo' | 'Accessibility';
  findingId: string;
  ruleCode: string;
  fixKind: FixKind;
  confidence: FixConfidence;
  requiresManualReview: boolean;
  guidance: string;
  codeBefore: string | null;
  codeAfter: string | null;
  generatedBy: string;
  status: FixReviewStatus;
  generatedAt: string;
  updatedAt: string;
}

// ---- BE-FIX-001 (all optional on FixRecommendation so older payloads still type-check) ----

export type FixType = 'CodeChange' | 'ContentChange' | 'ConfigChange' | 'GuidanceOnly';
export type ConfidenceBand = 'High' | 'Medium' | 'Low';
export type ReviewRequirement = 'None' | 'Recommended' | 'Required';
/** 'ReadyToUse' still means "copy it and review it in your codebase" — nothing is applied for you. */
export type FixPresentation = 'ReadyToUse' | 'ReviewBeforeUse' | 'ManualReviewRequired';

export interface ConfidenceFactor { code: string; effect: number; text: string }
export interface ReviewReason { code: string; text: string }
export interface FixPlaceholder { token: string; hint: string }
export interface FixCodeExample {
  id: string;
  label: string;
  language: string;
  before: string | null;
  beforeTruncated: boolean;
  after: string;
  notes: string | null;
  placeholders: FixPlaceholder[];
  targetSelector: string | null;
}
export interface FixReference { title: string; url: string }
export interface UserRef { userId: string; displayName: string }

export interface ReviewMark {
  markId: string;
  state: 'MarkedForReview' | 'Cleared';
  note: string | null;
  markedBy: UserRef;
  markedAt: string;
  assignee: UserRef | null;
  clearedBy: UserRef | null;
  clearedAt: string | null;
  callerCanClear: boolean;
  /** Send as If-Match (in quotes) when updating or clearing the mark. */
  eTag: string;
}

export interface FixProblemSection {
  title: string; severity: string; changeStatus: string; websiteName: string; url: string | null; description: string;
}
export interface FixEvidenceRef { type: string; elementCount: number; summary: string }

// ---- FE-FIX-001: Fix Center DTOs (mirror FixModels.cs) ----

export interface FixCenterSummary {
  problemsWithFixes: number;
  fixGroups: number;
  byConfidenceBand: Partial<Record<ConfidenceBand, number>>;
  byFixType: Partial<Record<FixType, number>>;
  byCategory: Record<string, number>;
  manualReviewRequired: number;
  markedForReview: number;
  assignedToMe: number;
}

export interface FixGroupListItem {
  ruleCode: string; ruleTitle: string; category: string; templateKey: string; fixType: FixType;
  baseConfidenceBand: ConfidenceBand; defaultReviewRequirement: ReviewRequirement; highestSeverity: string;
  problemCount: number; affectedElements: number; websiteCount: number; markedForReviewCount: number; impactSummary: string;
}

export interface FixGroupProblem {
  findingId: string; source: 'Seo' | 'Accessibility'; websiteId: string; websiteName: string; url: string | null;
  severity: string; changeStatus: string; occurrences: number; markedForReview: boolean;
}

export interface FixPage<T> { items: T[]; page: number; pageSize: number; totalCount: number }

export interface FixGroupDetail {
  ruleCode: string; ruleTitle: string; category: string; templateKey: string; templateVersion: number; fixType: FixType;
  baseConfidenceBand: ConfidenceBand; defaultReviewRequirement: ReviewRequirement; impact: string; steps: string[];
  genericExamples: FixCodeExample[]; references: FixReference[];
  problems: FixPage<FixGroupProblem>;
}

export interface ReviewMarkListItem {
  markId: string; findingId: string; source: 'Seo' | 'Accessibility'; websiteId: string; websiteName: string; ruleCode: string;
  ruleTitle: string; url: string | null; severity: string; state: string; notePreview: string | null;
  markedBy: UserRef; assignee: UserRef | null; markedAt: string;
}

export interface FixActivity { eventId: string; action: string; actor: UserRef | null; occurredAt: string; text: string }

export interface FixGroupFilters {
  websiteId?: string; category?: string; confidence?: string; fixType?: string; review?: string; q?: string; sort?: string; page?: number;
  /** Already supported by GET /v1/fix-center/groups (1..max, default 25). */
  pageSize?: number;
}

export interface FixRecommendationDetails {
  problem?: FixProblemSection | null;
  evidence?: FixEvidenceRef | null;
  templateKey?: string | null;
  templateVersion?: number | null;
  fixType?: FixType | null;
  confidenceScore?: number | null;
  confidenceBand?: ConfidenceBand | null;
  confidenceFactors?: ConfidenceFactor[] | null;
  reviewRequirement?: ReviewRequirement | null;
  reviewReasons?: ReviewReason[] | null;
  presentation?: FixPresentation | null;
  reviewWarning?: string | null;
  impact?: string | null;
  steps?: string[] | null;
  codeExamples?: FixCodeExample[] | null;
  beforeAfterMetadata?: Record<string, unknown> | null;
  references?: FixReference[] | null;
  otherElementsCount?: number;
  otherElementSelectors?: string[] | null;
  reviewMark?: ReviewMark | null;
  isCurrent?: boolean;
  disclaimer?: string | null;
}
