import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type { OnPageStatusResult, OnPageStatusUpdate } from '../types/issueStatus';
import type {
  MdAffectedPage, MdExportParams, MdExportResult, MdIssue, MdIssueDetail, MdListParams, MdPageRow, MdRecommendation, MdRunResult, MdSummary,
} from '../types/metadataAnalysis';

// DG-ON-005: Metadata & Heading Analysis (BE-ON-005), nested under the audit like Technical SEO.
const base = (websiteId: string, auditId: string) => `/v1/websites/${websiteId}/audits/${auditId}/metadata-analysis`;

/** Added only when given, so callers that do not cancel pass no config key. */
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

/// Empty filter values are dropped so they are not sent as `search=`.
const toParams = (p: Partial<MdListParams>) => ({
  pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, status: p.status || undefined,
  indexability: p.indexability || undefined, issueCategory: p.issueCategory || undefined, contentType: p.contentType || undefined,
  severity: p.severity || undefined, category: p.category || undefined, issueType: p.issueType || undefined, ruleCode: p.ruleCode || undefined,
  sortBy: p.sortBy, sortDirection: p.sortBy ? p.sortDirection : undefined,
});

export async function getMetadataSummary(websiteId: string, auditId: string, signal?: AbortSignal): Promise<MdSummary> {
  const { data } = await api.get<ApiResponse<MdSummary>>(`${base(websiteId, auditId)}/summary`, withSignal(signal));
  return data.payload!;
}

/// Queues the analysis (202). 409 = audit not completed or no extracted facts. A run already queued/running comes back with `alreadyInProgress`.
export async function runMetadataAnalysis(websiteId: string, auditId: string): Promise<MdRunResult> {
  const { data } = await api.post<ApiResponse<MdRunResult>>(`${base(websiteId, auditId)}/run`, {});
  return data.payload!;
}

export async function listMetadataPages(websiteId: string, auditId: string, p: MdListParams, signal?: AbortSignal): Promise<PagedResult<MdPageRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<MdPageRow>>>(`${base(websiteId, auditId)}/pages`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

/// Metadata and heading findings, one row per rule; `issueType` selects which.
export async function listMetadataIssues(websiteId: string, auditId: string, p: MdListParams, signal?: AbortSignal): Promise<PagedResult<MdIssue>> {
  const { data } = await api.get<ApiResponse<PagedResult<MdIssue>>>(`${base(websiteId, auditId)}/issues`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

/// GAP-24: the unified status of the rule across the website, or IgnoredThisRun for this audit only. Resolved is not accepted (422).
export async function updateMetadataIssueStatus(websiteId: string, auditId: string, issueId: string, body: OnPageStatusUpdate): Promise<OnPageStatusResult> {
  const { data } = await api.patch<ApiResponse<OnPageStatusResult>>(`${base(websiteId, auditId)}/issues/${issueId}/status`, body);
  return data.payload!;
}

export async function getMetadataIssue(websiteId: string, auditId: string, issueId: string, signal?: AbortSignal): Promise<MdIssueDetail> {
  const { data } = await api.get<ApiResponse<MdIssueDetail>>(`${base(websiteId, auditId)}/issues/${issueId}`, withSignal(signal));
  return data.payload!;
}

/// Only `search`, `indexability` and paging are supported by the endpoint.
export async function listMetadataIssuePages(websiteId: string, auditId: string, issueId: string, p: MdListParams, signal?: AbortSignal): Promise<PagedResult<MdAffectedPage>> {
  const { data } = await api.get<ApiResponse<PagedResult<MdAffectedPage>>>(`${base(websiteId, auditId)}/issues/${issueId}/pages`, {
    params: { pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, indexability: p.indexability || undefined }, ...withSignal(signal),
  });
  return data.payload!;
}

/// Not paged: the audit's open issues' recommendations in one list.
export async function listMetadataRecommendations(websiteId: string, auditId: string, signal?: AbortSignal): Promise<MdRecommendation[]> {
  const { data } = await api.get<ApiResponse<MdRecommendation[]>>(`${base(websiteId, auditId)}/recommendations`, withSignal(signal));
  return data.payload!;
}

/// Backend-generated CSV of the whole filtered dataset (not the visible page). The filename comes from Content-Disposition.
export async function exportMetadataAnalysis(websiteId: string, auditId: string, p: MdExportParams): Promise<MdExportResult> {
  const { scope, ...filters } = p;
  const res = await api.get<Blob>(`${base(websiteId, auditId)}/export`, { params: { ...toParams(filters), scope }, responseType: 'blob' });
  const disposition = String(res.headers?.['content-disposition'] ?? '');
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)?.[1];
  return { blob: res.data, filename: name ? decodeURIComponent(name) : `metadata-analysis-${scope}.csv` };
}
