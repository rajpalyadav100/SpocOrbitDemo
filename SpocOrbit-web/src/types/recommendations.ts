// FE-ON-011: Page Optimization Recommendations & AI Assistance. Hand-copied view of the BE-ON-011 / BE-ON-012 contract.
// ASSUMED CONTRACT (the backend routes were not available when this was written; see DG-ON-011-FE-NOTES.md). Change only this file and
// api/recommendationsApi.ts when the real DTOs differ. Permissions, allowed status changes and usage limits are the server's: the UI only shows what is sent.

export type RecTabKey = 'overview' | 'list' | 'assistant' | 'versions' | 'usage' | 'settings';
export type RecType = 'TitleMeta' | 'HeadingOutline' | 'ContentBrief' | 'FaqIdeas' | 'InternalLinks' | 'Other';
export type RecPriority = 'High' | 'Medium' | 'Low';
export type RecStatus = 'Pending' | 'InReview' | 'Approved' | 'Dismissed' | 'Completed';
export type RecSource = 'Rule' | 'Ai' | 'RuleAndAi' | 'Manual';
/** What the signed-in user may do with one recommendation, as decided by the server. */
export type RecAction = 'edit' | 'approve' | 'dismiss' | 'review' | 'complete' | 'copy' | 'restore' | 'createFixTask';

export interface RecListItem {
  id: string;
  pageUrl: string;
  title: string;
  type: RecType;
  priority: RecPriority;
  status: RecStatus;
  source: RecSource;
  updatedAt: string;
  hasSuggestion: boolean;
  allowedActions: RecAction[];
}

export interface RecListParams {
  pageNumber: number;
  pageSize: number;
  auditId?: string;
  search?: string;
  type?: RecType;
  priority?: RecPriority;
  status?: RecStatus;
  source?: RecSource;
  /** GAP-31: only recommendations carrying this tag (case-insensitive exact match on the server). */
  tag?: string;
  dateFrom?: string;
  dateTo?: string;
}

export interface RecDistributionItem {
  key: string;
  label: string;
  count: number;
}

export interface RecAiUsage {
  used: number;
  total: number;
  remaining: number;
  percent: number;
  plan: string | null;
  resetsAt: string | null;
  canUpgrade: boolean;
}

export interface RecOverview {
  total: number;
  approved: number;
  inReview: number;
  pending: number;
  dismissed: number;
  byType: RecDistributionItem[];
  byPriority: RecDistributionItem[];
  insights: Array<{ severity: string; text: string }>;
  /** Null when the usage service is unavailable: the UI says so instead of showing 0. */
  aiUsage: RecAiUsage | null;
  canCreate: boolean;
  canGenerate: boolean;
}

export interface RecAiSuggestion {
  title: string | null;
  metaDescription: string | null;
  content: string | null;
  additionalIdeas: Array<{ type: string; label: string }>;
  explanation: string | null;
  source: string;
  generatedAt: string;
  evidenceRefs: string[];
}

export interface RecDetail extends RecListItem {
  auditId: string | null;
  description: string;
  suggestedAction: string | null;
  /** Only shown when the backend supplies it. */
  expectedImpact: string | null;
  currentTitle: string | null;
  currentMetaDescription: string | null;
  createdAt: string;
  notes: string | null;
  assigneeId: string | null;
  tags: string[];
  aiSuggestion: RecAiSuggestion | null;
  /** Status values the server allows next (the form offers nothing else). */
  allowedStatuses: RecStatus[];
  linkedEvidenceIds: string[];
  linkedIssueIds: string[];
}

export interface RecFinding {
  id: string;
  title: string;
  ruleCode: string;
  severity: string;
  status: string;
  pageUrl: string;
  lastDetectedAt: string | null;
  description: string | null;
  value: string | null;
  /** Path of the existing SEO issue page, when the backend knows one. */
  issuePath: string | null;
}

export interface RecPerformanceMetric {
  name: string;
  /** Null = no measurement. Never shown as 0. */
  value: number | null;
  unit: string | null;
  source: string | null;
  device: string | null;
  measuredAt: string | null;
  kind: 'Lab' | 'Field';
}

export interface RecEvidence {
  pageUrl: string;
  crawledAt: string | null;
  pageFacts: Array<{ label: string; value: string | null }>;
  headings: Array<{ level: string; text: string }>;
  findings: RecFinding[];
  performanceMetrics: RecPerformanceMetric[];
}

export interface RecVersion {
  id: string;
  versionNumber: number;
  summary: string | null;
  preview: string | null;
  changedBy: string | null;
  changedAt: string;
  source: string;
  status: RecStatus;
  isCurrent: boolean;
  canRestore: boolean;
}

export interface RecVersionCompare {
  from: RecVersion;
  to: RecVersion;
  summary: string | null;
  fields: Array<{ field: string; previous: string | null; updated: string | null }>;
}

export interface RecActivity {
  id: string;
  kind: 'Created' | 'Updated' | 'AiGenerated' | 'VersionSaved' | 'Approved' | 'Dismissed' | 'Restored';
  actor: string | null;
  at: string;
}

export interface RecInput {
  auditId?: string;
  pageUrl: string;
  type: RecType;
  priority: RecPriority;
  title: string;
  notes: string;
  status: RecStatus;
  assigneeId: string | null;
  tags: string[];
  createFixTask: boolean;
  evidenceIds: string[];
  issueIds: string[];
  /** The text the user kept after editing. The server sets `source`; it is never saved as approved. */
  aiSuggestion: { title: string | null; metaDescription: string | null; content: string | null } | null;
}

export type RecBulkAction = 'approve' | 'dismiss' | 'changePriority' | 'changeStatus';

export interface RecBulkRequest {
  ids: string[];
  action: RecBulkAction;
  priority?: RecPriority;
  status?: RecStatus;
}

export interface RecBulkResult {
  results: Array<{ id: string; success: boolean; error: string | null }>;
}

export type AiGenerationType = 'TitleMeta' | 'HeadingOutline' | 'ContentBrief' | 'FaqIdeas' | 'InternalLinks' | 'CustomPrompt';
export type AiTone = 'Professional' | 'Friendly' | 'Persuasive' | 'Neutral';
export type AiLength = 'Short' | 'Standard' | 'Long';

export interface AiGenerateRequest {
  type: AiGenerationType;
  auditId?: string;
  pageUrl: string;
  keywords: string[];
  context: string;
  prompt?: string;
  tone: AiTone;
  length: AiLength;
  includePageFacts: boolean;
}

export interface AiGenerateResult {
  type: AiGenerationType;
  title: string | null;
  metaDescription: string | null;
  content: string;
  explanation: string | null;
  supportingFacts: string[];
  creditsUsed: number;
  generatedAt: string;
}

export interface AiUsageDetail extends RecAiUsage {
  byFeature: Array<{ feature: string; credits: number; percent: number }>;
}

export interface AiUsageHistoryItem {
  id: string;
  date: string;
  feature: string;
  credits: number;
  pageUrl: string | null;
  status: string | null;
}

export interface AiUsageHistoryParams {
  pageNumber: number;
  pageSize: number;
  dateFrom?: string;
  dateTo?: string;
}

export interface RecSettings {
  enableRules: boolean;
  enableAi: boolean;
  defaultStatus: RecStatus;
  defaultPriority: RecPriority;
  defaultAssigneeId: string | null;
  createFixTaskByDefault: boolean;
  showAiUsage: boolean;
  maxAiPerDay: number;
  /** Plan ceiling for `maxAiPerDay`; null = none sent. */
  maxAiPerDayLimit: number | null;
  allowedModels: string[];
  availableModels: string[];
  temperature: number;
  includePageFacts: boolean;
  supportsAssignee: boolean;
  supportsFixTask: boolean;
  canEdit: boolean;
}
