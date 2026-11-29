// FE-ON-009 / DG-ON-009: Structured Data Detection & Validation. Mirrors StructuredDataController / Application/Models/StructuredData/StructuredDataModels.cs (BE-ON-009).
// Camel-case JSON with string enums. The backend omits null fields, so every nullable value is optional. An audit id is a crawl job id.

import type { IssueStatus } from './issueStatus';

export type SdProcessingStatus = 'NotEvaluated' | 'Pending' | 'Running' | 'Completed' | 'CompletedWithErrors' | 'Failed' | 'Skipped';
export type SdSeverity = 'Error' | 'Warning' | 'Info';
/** Parsing (could the markup be read) and validation (does it satisfy the schema definition) are separate results. */
export type SdParsingStatus = 'Valid' | 'Unsupported' | 'Invalid' | 'Failed';
export type SdValidationStatus = 'Valid' | 'NotValidated' | 'Warning' | 'Invalid';
export type SdSourceFormat = 'JsonLd' | 'Microdata';
/** Informational only; never a guarantee of a Google rich result and never a substitute for the validation status. */
export type SdEligibility = 'NotEvaluated' | 'Unknown' | 'Eligible' | 'NotEligible';
/**
 * GAP-18: the unified issue status (Fixed = a user's unverified claim) applies to the rule for the whole website; GAP-10: IgnoredThisRun applies to one
 * audit only. Resolved is never requested by a user.
 */
export type SdIssueStatus = IssueStatus | 'Resolved' | 'IgnoredThisRun';
export type SdTabKey = 'issues' | 'pages' | 'entities' | 'types' | 'history';

export interface SdRunResult {
  auditId: string;
  runId: string;
  status: string;
  message: string;
  alreadyInProgress: boolean;
}

export interface SdDistributionItem {
  key: string;
  label: string;
  count: number;
}

/** A validation source and its version, with the entities it validated. */
export interface SdSource {
  source: string;
  version: string;
  entities: number;
}

/** `level` is the backend's wording; it is mapped to a tone for display only. */
export interface SdInsight {
  level: string;
  message: string;
}

export interface SdSummary {
  websiteId: string;
  auditId: string;
  status: SdProcessingStatus;
  evaluatedAt?: string | null;
  validatorVersion?: string | null;
  ruleSetVersion?: string | null;
  pagesAnalyzed: number;
  pagesWithStructuredData: number;
  pagesWithoutStructuredData: number;
  totalEntities: number;
  validEntities: number;
  invalidEntities: number;
  warningEntities: number;
  notValidatedEntities: number;
  totalIssues: number;
  schemaTypes: SdDistributionItem[];
  validation: SdDistributionItem[];
  sources: SdSource[];
  insights: SdInsight[];
  failedPages: number;
  disclaimer: string;
}

export interface SdIssue {
  id: string;
  ruleCode: string;
  ruleName: string;
  schemaType: string;
  category: string;
  severity: SdSeverity;
  ruleVersion: string;
  validatorVersion: string;
  affectedPages: number;
  occurrences: number;
  status: SdIssueStatus;
  exampleEvidence?: string | null;
  recommendation: string;
  firstDetectedAt?: string | null;
  lastDetectedAt?: string | null;
}

export interface SdAffected {
  crawlPageId: string;
  url: string;
  entityId?: string | null;
  property?: string | null;
  message: string;
  evidence?: string | null;
}

export interface SdIssueHistoryRow {
  auditId: string;
  evaluatedAt: string;
  affectedPages: number;
  status: string;
}

export interface SdIssueDetail {
  issue: SdIssue;
  auditId: string;
  description: string;
  recommendation: string;
  validationSource: string;
  validatorVersion: string;
  totalOccurrences: number;
  /** The first affected pages as one array (not paged); `issue.affectedPages` is the real count. */
  affectedPages: SdAffected[];
  sourceSnippet?: string | null;
  evaluatedAt?: string | null;
  history: SdIssueHistoryRow[];
}

export interface SdStatusResult {
  issueId: string;
  ruleCode: string;
  status: string;
  updatedFindings: number;
}

/** GAP-18: the unified issue status (website-wide) or GAP-10's IgnoredThisRun (this audit only). */
export interface SdStatusUpdate {
  status: IssueStatus | 'IgnoredThisRun';
}

export interface SdPage {
  crawlPageId: string;
  url: string;
  entityCount: number;
  schemaTypes: string[];
  parsingStatus: SdParsingStatus;
  validationStatus: SdValidationStatus;
  issueCount: number;
  lastCrawledAt?: string | null;
}

export interface SdEntity {
  id: string;
  crawlPageId: string;
  pageUrl: string;
  schemaType?: string | null;
  entityName?: string | null;
  sourceFormat: SdSourceFormat;
  parsingStatus: SdParsingStatus;
  validationStatus: SdValidationStatus;
  richResultEligibility: SdEligibility;
  validatorVersion: string;
  detectedAt: string;
  issueCount: number;
}

export interface SdProperty {
  property: string;
  value?: string | null;
  /** The backend's property result (for example Valid, Warning, Error). */
  status: string;
  message?: string | null;
  ruleCode?: string | null;
}

export interface SdParseIssue {
  code: string;
  message: string;
  property?: string | null;
  snippet?: string | null;
}

export interface SdAuditRun {
  auditId: string;
  completedAt?: string | null;
  ruleSetVersion?: string | null;
}

export interface SdEntityDetail {
  entity: SdEntity;
  auditId: string;
  originalType?: string | null;
  typeSupport: string;
  entityIdentifier?: string | null;
  /** The normalized JSON; absent when it could not be produced. */
  normalizedData?: unknown;
  /** The original markup, when the backend kept it. */
  rawData?: string | null;
  parsingIssues: SdParseIssue[];
  properties: SdProperty[];
  errors: string[];
  warnings: string[];
  validationSource: string;
  disclaimer: string;
  auditRun: SdAuditRun;
}

/** Filters of the list endpoints; each endpoint accepts only its own subset. */
export interface SdListParams {
  pageNumber: number;
  pageSize: number;
  search?: string;
  status?: string;
  severity?: string;
  schemaType?: string;
  format?: string;
  ruleCode?: string;
  parsingStatus?: string;
  validationStatus?: string;
}

/** GAP-07: tabs the CSV export supports (Affected Pages, Schema Types and Validation History have none). */
export type SdExportScope = 'issues' | 'entities';

/** GAP-07: the tab's filters (no paging: the server exports the whole filtered set) plus the scope. */
export interface SdExportParams extends Omit<SdListParams, 'pageNumber' | 'pageSize'> {
  scope: SdExportScope;
}

export interface SdExportResult {
  blob: Blob;
  filename: string;
}
