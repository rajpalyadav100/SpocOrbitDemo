import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type {
  CqAffectedPage, CqEvidence, CqExportParams, CqExportResult, CqHistoryEntry, CqIssue, CqIssueDetail, CqListParams, CqPageRow,
  CqRunResult, CqSimilarityRow, CqStatusResult, CqStatusUpdate, CqSummary,
} from '../types/contentQuality';

// DG-ON-006: Content Quality & Page Relevance (BE-ON-006 ContentAnalysisController), nested under the audit like Metadata Analysis.
const base = (websiteId: string, auditId: string) => `/v1/websites/${websiteId}/audits/${auditId}/content-quality`;

const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

/// Empty filter values are dropped so they are not sent as `search=`.
const toParams = (p: Partial<CqListParams>) => ({
  pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, status: p.status || undefined, severity: p.severity || undefined,
  category: p.category || undefined, ruleCode: p.ruleCode || undefined, pageType: p.pageType || undefined, issueState: p.issueState || undefined,
  kind: p.kind || undefined, sortBy: p.sortBy, sortDirection: p.sortBy ? p.sortDirection : undefined,
});

export async function getContentSummary(websiteId: string, auditId: string, signal?: AbortSignal): Promise<CqSummary> {
  const { data } = await api.get<ApiResponse<CqSummary>>(`${base(websiteId, auditId)}/summary`, withSignal(signal));
  return data.payload!;
}

/// Queues the analysis (202). 409 = audit not completed or no extracted main content. A run already queued/running comes back with `alreadyInProgress`.
export async function runContentAnalysis(websiteId: string, auditId: string): Promise<CqRunResult> {
  const { data } = await api.post<ApiResponse<CqRunResult>>(`${base(websiteId, auditId)}/run`, {});
  return data.payload!;
}

/// One row per rule. The Recommendations tab is built from this list too: the backend has no recommendations list endpoint.
export async function listContentIssues(websiteId: string, auditId: string, p: CqListParams, signal?: AbortSignal): Promise<PagedResult<CqIssue>> {
  const { data } = await api.get<ApiResponse<PagedResult<CqIssue>>>(`${base(websiteId, auditId)}/issues`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

export async function listContentPages(websiteId: string, auditId: string, p: CqListParams, signal?: AbortSignal): Promise<PagedResult<CqPageRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<CqPageRow>>>(`${base(websiteId, auditId)}/pages`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

/// Candidates for review (not penalties), best match first. Only `search`, `kind` and paging are used.
export async function listContentSimilarity(websiteId: string, auditId: string, p: CqListParams, signal?: AbortSignal): Promise<PagedResult<CqSimilarityRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<CqSimilarityRow>>>(`${base(websiteId, auditId)}/similarity`, {
    params: { pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, kind: p.kind || undefined }, ...withSignal(signal),
  });
  return data.payload!;
}

export async function getContentIssue(websiteId: string, auditId: string, issueId: string, signal?: AbortSignal): Promise<CqIssueDetail> {
  const { data } = await api.get<ApiResponse<CqIssueDetail>>(`${base(websiteId, auditId)}/issues/${issueId}`, withSignal(signal));
  return data.payload!;
}

/// Only `search` and paging are supported by the endpoint.
export async function listContentIssuePages(websiteId: string, auditId: string, issueId: string, p: CqListParams, signal?: AbortSignal): Promise<PagedResult<CqAffectedPage>> {
  const { data } = await api.get<ApiResponse<PagedResult<CqAffectedPage>>>(`${base(websiteId, auditId)}/issues/${issueId}/pages`, {
    params: { pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined }, ...withSignal(signal),
  });
  return data.payload!;
}

export async function getContentIssueEvidence(websiteId: string, auditId: string, issueId: string, signal?: AbortSignal): Promise<CqEvidence> {
  const { data } = await api.get<ApiResponse<CqEvidence>>(`${base(websiteId, auditId)}/issues/${issueId}/evidence`, withSignal(signal));
  return data.payload!;
}

export async function listContentIssueHistory(websiteId: string, auditId: string, issueId: string, signal?: AbortSignal): Promise<CqHistoryEntry[]> {
  const { data } = await api.get<ApiResponse<CqHistoryEntry[]>>(`${base(websiteId, auditId)}/issues/${issueId}/history`, withSignal(signal));
  return data.payload!;
}

/// GAP-34: the unified status of the rule across the website (including later audits), or IgnoredThisRun for this audit only. Resolved is not accepted (422).
export async function updateContentIssueStatus(websiteId: string, auditId: string, issueId: string, body: CqStatusUpdate): Promise<CqStatusResult> {
  const { data } = await api.put<ApiResponse<CqStatusResult>>(`${base(websiteId, auditId)}/issues/${issueId}/status`, body);
  return data.payload!;
}

/// Backend-generated CSV of the whole filtered dataset (not the visible page); `scope` is pages or issues. The filename comes from Content-Disposition.
export async function exportContentQuality(websiteId: string, auditId: string, p: CqExportParams): Promise<CqExportResult> {
  const { scope, ...filters } = p;
  const res = await api.get<Blob>(`${base(websiteId, auditId)}/export`, { params: { ...toParams(filters), scope }, responseType: 'blob' });
  const disposition = String(res.headers?.['content-disposition'] ?? '');
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)?.[1];
  return { blob: res.data, filename: name ? decodeURIComponent(name) : `content-quality-${scope}.csv` };
}
