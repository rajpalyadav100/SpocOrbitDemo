// FE-ON-010: Keyword Mapping & Cannibalization view types. These are the shapes the screens work with (one row per PAGE). The BE-ON-010 API stores one row
// per keyword assignment; `api/keywordMappingApi.ts` translates between the two, so a backend contract change only touches that file and this one.

export type KmIntent = 'Informational' | 'Transactional' | 'Commercial' | 'Navigational';
export type KmMappingStatus = 'Mapped' | 'NotMapped';
export type KmCandidateStatus = 'Open' | 'InReview' | 'Accepted' | 'Dismissed' | 'Resolved';
export type KmImpact = 'High' | 'Medium' | 'Low';
export type KmChangeType = 'Created' | 'Updated' | 'Removed';
export type KmTabKey = 'overview' | 'mapping' | 'cannibalization' | 'history';

export interface KmDistributionItem {
  key: string;
  label: string;
  count: number;
}

/** `level` is free text from the backend; it only picks an icon. The sentence is the backend's. */
export interface KmInsight {
  level: string;
  message: string;
}

export interface KmSummary {
  auditId: string;
  pagesAnalyzed: number;
  pagesMapped: number;
  totalKeywords: number;
  primaryKeywords: number;
  secondaryKeywords: number;
  cannibalizationCandidates: number;
  /** Mapped / Not mapped page counts (the chart). */
  mappingStatus: KmDistributionItem[];
  /** Candidates per search intent (the bars). */
  byIntent: KmDistributionItem[];
  insights: KmInsight[];
  evaluatedAt: string | null;
}

/** Every metric is null when the backend has no (or no authorized) value; the UI shows "Unavailable" and never estimates. */
export interface KmKeywordMetrics {
  searchVolume: number | null;
  difficulty: number | null;
  rankingPosition: number | null;
  rankingUrl: string | null;
}

export interface KmKeyword extends KmKeywordMetrics {
  keyword: string;
}

export interface KmMapping {
  /** Null for a page with no mapping yet (status NotMapped). */
  id: string | null;
  crawlPageId: string;
  pageUrl: string;
  pageTitle: string | null;
  primaryKeyword: string | null;
  secondaryKeywords: string[];
  intent: KmIntent | null;
  status: KmMappingStatus;
  updatedAt: string | null;
}

export interface KmMappingDetail extends KmMapping {
  notes: string | null;
  primaryMetrics: KmKeywordMetrics | null;
}

export interface KmMappingInput {
  pageUrl: string;
  primaryKeyword: string;
  secondaryKeywords: string[];
  intent: KmIntent | null;
  notes?: string;
}

export interface KmCandidate {
  id: string;
  keyword: string;
  competingPages: number;
  intent: KmIntent | null;
  /** Percent 0-100, or null when the backend did not compute it. */
  similarity: number | null;
  impact: KmImpact | null;
  status: KmCandidateStatus;
  firstDetectedAt: string | null;
  lastDetectedAt: string | null;
}

export interface KmCompetingPage {
  crawlPageId: string;
  url: string;
  mapping: 'Primary' | 'Secondary';
  wordCount: number | null;
  similarity: number | null;
  rankingPosition: number | null;
}

export interface KmCandidateDetail {
  candidate: KmCandidate;
  explanation: string | null;
  competingPages: KmCompetingPage[];
  recommendations: string[];
}

/** `available: false` = the backend could not evaluate this signal (unavailable), as opposed to a signal that is simply absent from the list. */
export interface KmSignal {
  key: string;
  level: string;
  message: string;
  available: boolean;
}

export interface KmComparisonRow {
  section: string;
  /** One value per page in `pages`, null = the backend has no value for that page. */
  values: Array<string | null>;
}

export interface KmComparison {
  pages: string[];
  rows: KmComparisonRow[];
  similarity: number | null;
}

export interface KmEvidence {
  signals: KmSignal[];
  comparison: KmComparison | null;
}

/** Review = InReview, Ignore This Run = Dismissed. */
export interface KmStatusUpdate {
  status: 'InReview' | 'Dismissed';
}

export interface KmStatusResult {
  candidateId: string;
  status: KmCandidateStatus;
}

export interface KmHistoryEntry {
  id: string;
  crawlPageId: string | null;
  pageUrl: string;
  previousPrimaryKeyword: string | null;
  newPrimaryKeyword: string | null;
  previousSecondaryKeywords: string[];
  newSecondaryKeywords: string[];
  changeType: KmChangeType;
  changedBy: string | null;
  changedAt: string;
}

interface Paging {
  pageNumber: number;
  pageSize: number;
}

export interface KmMappingListParams extends Paging {
  search?: string;
  status?: KmMappingStatus;
  intent?: KmIntent;
}

export interface KmCandidateListParams extends Paging {
  search?: string;
  intent?: KmIntent;
  minSimilarity?: number;
  maxSimilarity?: number;
  status?: KmCandidateStatus;
  impact?: KmImpact;
}

export interface KmHistoryListParams extends Paging {
  search?: string;
  changeType?: KmChangeType;
  changedBy?: string;
  /** yyyy-mm-dd */
  dateFrom?: string;
  dateTo?: string;
}

export type KmExportParams = { scope: 'mappings' } & Omit<KmMappingListParams, 'pageNumber' | 'pageSize'>
  | { scope: 'candidates' } & Omit<KmCandidateListParams, 'pageNumber' | 'pageSize'>;
