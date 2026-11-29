// DG-ON-012 / FE-ON-012-F2: page-wise fix plans, implementation tracking, re-audit comparison and improvement history.
// Hand-copied from the BE-ON-012-F2 contract AS ASSUMED in DG-ON-012-F2-NOTES.md (the contract was not supplied). Change this file and
// `api/performanceFixApi.ts` together. Everything is keyed to one performance page; nothing here deploys or executes code.

import type { PerfDevice, PerfMeasurement, PerfMetricName, PerfPriority, PerfRecMetric, PerfTrendSeries } from './performance';

export type FixItemStatus = 'Pending' | 'InProgress' | 'Completed' | 'Blocked' | 'Deferred';
export type FixPlanStatus = 'Draft' | 'Active' | 'Completed' | 'Archived';
export type FixResult = 'Improved' | 'Regressed' | 'Unchanged';

export interface FixPlanProgress {
  totalItems: number;
  completedItems: number;
  pendingItems: number;
  inProgressItems: number;
  blockedItems: number;
  deferredItems: number;
  /** 0-100, computed by the server from the checklist. */
  completionPercent: number;
}

export interface FixPlanSummary extends FixPlanProgress {
  id: string;
  name: string;
  pageId: string;
  pageUrl: string;
  status: FixPlanStatus;
  baselineAuditId: string;
  baselineScore: number | null;
  targetScore: number | null;
  createdBy: string;
  createdAt: string;
  updatedAt: string;
}

export interface FixPlanRecommendationRef { id: string; title: string; metric: PerfRecMetric; priority: PerfPriority }

export interface FixPlanItem {
  id: string;
  planId: string;
  title: string;
  recommendationId: string | null;
  recommendationTitle: string | null;
  metric: PerfRecMetric;
  priority: PerfPriority;
  effort: PerfPriority;
  instructions: string | null;
  assignedUserId: string | null;
  assignedUserName: string | null;
  status: FixItemStatus;
  notes: string | null;
  updatedAt: string;
  /** Concurrency token, sent back as `If-Match` on a write (same convention as Fix Center review marks). */
  eTag: string | null;
}

export interface FixPlanDetail extends FixPlanSummary {
  description: string | null;
  websiteName: string;
  baselineAuditLabel: string;
  device: PerfDevice | null;
  source: string | null;
  measurementType: PerfMeasurement | null;
  items: FixPlanItem[];
  /** Recommendations of THIS page only; the only ones a task may be related to. */
  recommendations: FixPlanRecommendationRef[];
  assignmentSupported: boolean;
  assignableUsers: Array<{ id: string; name: string }>;
  canEdit: boolean;
  canChangeStatus: boolean;
}

export interface FixPlanListParams { pageId?: string; status?: FixPlanStatus; search?: string; pageNumber?: number; pageSize?: number }

export interface FixPlanList {
  items: FixPlanSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  canCreate: boolean;
}

export interface CreateFixPlanRequest {
  name: string;
  pageId: string;
  baselineAuditId: string;
  targetScore: number | null;
  description: string | null;
  recommendationIds: string[];
}

export interface UpdateFixPlanRequest { name: string; targetScore: number | null; description: string | null }

export interface FixPlanItemInput {
  title: string;
  recommendationId: string | null;
  metric: PerfRecMetric;
  priority: PerfPriority;
  effort: PerfPriority;
  instructions: string | null;
  assignedUserId: string | null;
  status: FixItemStatus;
  notes: string | null;
}

export interface FixPlanHistoryEntry {
  id: string;
  at: string;
  itemId: string;
  taskTitle: string;
  recommendationTitle: string | null;
  previousStatus: FixItemStatus | null;
  newStatus: FixItemStatus;
  changedBy: string;
  notes: string | null;
}

export interface FixPlanHistoryParams {
  status?: FixItemStatus;
  userId?: string;
  from?: string;
  to?: string;
  recommendationId?: string;
  pageNumber?: number;
  pageSize?: number;
}

export interface FixPlanHistoryPage {
  items: FixPlanHistoryEntry[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  /** Filter options: only users and recommendations that appear in this plan. */
  users: Array<{ id: string; name: string }>;
  recommendations: Array<{ id: string; title: string }>;
}

export interface FixGuideExample { title: string | null; language: string; code: string; fileContext: string | null }

export interface FixGuide {
  itemId: string;
  planId: string;
  pageId: string;
  pageUrl: string;
  title: string;
  metric: PerfRecMetric;
  priority: PerfPriority;
  effort: PerfPriority;
  expectedImpact: string | null;
  status: FixItemStatus;
  notes: string | null;
  whatToDo: string;
  whyItMatters: string | null;
  steps: string[];
  validation: string[];
  codeExamples: FixGuideExample[];
  resources: Array<{ title: string; url: string }>;
  /** `Illustrative` examples are never page measurements; `Measured` ones come from the page's own audits. */
  beforeAfter: Array<{ title: string; before: string; after: string; kind: 'Illustrative' | 'Measured' }>;
  canEdit: boolean;
  eTag: string | null;
}

// ---- re-audit comparison ----

export interface ComparisonSide {
  auditId: string;
  at: string;
  device: PerfDevice | null;
  source: string | null;
  measurementType: PerfMeasurement | null;
}

export interface ComparisonRow {
  metric: PerfMetricName;
  unit: string | null;
  before: number | null;
  after: number | null;
}

export interface PerfComparison {
  id: string;
  pageId: string;
  pageUrl: string;
  planId: string | null;
  baseline: ComparisonSide;
  current: ComparisonSide;
  /** The server's compatibility verdict; the UI also re-checks device, measurement type and provider. */
  compatible: boolean;
  incompatibleReason: string | null;
  rows: ComparisonRow[];
  /** Score / LCP / INP / CLS history of this page, one series per device + measurement + source. */
  trends: Record<'Score' | 'LCP' | 'INP' | 'CLS', PerfTrendSeries[]>;
}

export interface PerfComparisonSet { items: PerfComparison[]; canCreate: boolean }

/** Wire shapes of the comparison endpoints (PerformanceComparisonDto / PerformanceComparisonItemDto). One item is one metric on one device and Lab/Field type. */
export interface PerfComparisonItemDto {
  id: string; metricCode: string; metricName: string; measurementType: string; device: string; baselineValue: number | null; updatedValue: number | null; unit: string | null;
  difference: number | null; improvementPercent: number | null; outcome: string; unavailableReason: string | null;
  baselineMeasurementType: string | null; updatedMeasurementType: string | null; baselineProvider: string | null; updatedProvider: string | null;
  baselineMeasuredAt: string | null; updatedMeasuredAt: string | null;
}
export interface PerfComparisonDto {
  pageId: string; pageUrl: string; baselineAuditId: string; reauditId: string; fixPlanId: string | null; comparedAt: string | null;
  improved: number; regressed: number; unchanged: number; unavailable: number; unavailableReason: string | null; items: PerfComparisonItemDto[];
}

export interface ReauditRequest { baselineAuditId?: string; planId?: string; device?: string }
export interface CreateComparisonRequest { baselineAuditId?: string; planId?: string }

// ---- page improvement history ----

export type ImprovementEventType =
  | 'InitialAudit' | 'IssuesDetected' | 'RecommendationsGenerated' | 'FixPlanCreated' | 'ChecklistUpdated' | 'FixCompleted'
  | 'ReauditExecuted' | 'ComparisonCreated' | 'Improvement' | 'Regression'
  | 'Audit' | 'FixPlanUpdated' | 'ReauditRequested';

/** Wire shape of one improvement-history event (PerformanceTimelineEventDto). The backend returns a bare list, oldest first. */
export interface PerfTimelineEventDto {
  id: string | null; type: string; at: string; title: string; detail: string | null;
  auditId: string | null; planId: string | null; itemId: string | null; outcome: string | null;
}

export interface ImprovementEvent {
  id: string;
  at: string;
  type: ImprovementEventType;
  title: string;
  summary: string | null;
  status: string | null;
  planId: string | null;
  comparisonId: string | null;
  auditId: string | null;
}

export interface ImprovementHistoryParams { eventType?: ImprovementEventType; status?: string; from?: string; to?: string; pageNumber?: number; pageSize?: number }

export interface ImprovementHistoryPage {
  items: ImprovementEvent[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  /** Statuses present in this page's history, for the Status filter. */
  statuses: string[];
}
