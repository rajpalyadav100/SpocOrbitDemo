import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type {
  SdEntity, SdEntityDetail, SdExportParams, SdExportResult, SdIssue, SdIssueDetail, SdListParams, SdPage, SdRunResult, SdStatusResult, SdStatusUpdate, SdSummary,
} from '../types/structuredData';

// FE-ON-009: Structured Data Detection & Validation (BE-ON-009 StructuredDataController), nested under the audit like the other On-Page analyses.
// The backend has no schema-types or history endpoint yet, so none is called here. The CSV export was added in GAP-07.
const base = (websiteId: string, auditId: string) => `/v1/websites/${websiteId}/audits/${auditId}/structured-data`;

const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

/// Empty filter values are dropped so they are not sent as `search=`. This backend's paging parameter is `pageNumber`.
const toParams = (p: Partial<SdListParams>) => ({
  pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, status: p.status || undefined, severity: p.severity || undefined,
  schemaType: p.schemaType || undefined, format: p.format || undefined, ruleCode: p.ruleCode || undefined,
  parsingStatus: p.parsingStatus || undefined, validationStatus: p.validationStatus || undefined,
});

export async function getStructuredDataSummary(websiteId: string, auditId: string, signal?: AbortSignal): Promise<SdSummary> {
  const { data } = await api.get<ApiResponse<SdSummary>>(`${base(websiteId, auditId)}/summary`, withSignal(signal));
  return data.payload!;
}

/// Queues the analysis (202). 409 = audit not completed or no extracted page facts. A run already queued/running comes back with `alreadyInProgress`.
export async function runStructuredDataAnalysis(websiteId: string, auditId: string): Promise<SdRunResult> {
  const { data } = await api.post<ApiResponse<SdRunResult>>(`${base(websiteId, auditId)}/run`, {});
  return data.payload!;
}

export async function listStructuredDataIssues(websiteId: string, auditId: string, p: SdListParams, signal?: AbortSignal): Promise<PagedResult<SdIssue>> {
  const { data } = await api.get<ApiResponse<PagedResult<SdIssue>>>(`${base(websiteId, auditId)}/issues`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

/// The detail carries the rule, the first affected pages (not paged), the source snippet and the history.
export async function getStructuredDataIssue(websiteId: string, auditId: string, issueId: string, signal?: AbortSignal): Promise<SdIssueDetail> {
  const { data } = await api.get<ApiResponse<SdIssueDetail>>(`${base(websiteId, auditId)}/issues/${issueId}`, withSignal(signal));
  return data.payload!;
}

/// Open or Ignored only (Resolved follows a passed verification). Never changes the website's content.
export async function updateStructuredDataIssueStatus(websiteId: string, auditId: string, issueId: string, body: SdStatusUpdate): Promise<SdStatusResult> {
  const { data } = await api.patch<ApiResponse<SdStatusResult>>(`${base(websiteId, auditId)}/issues/${issueId}/status`, body);
  return data.payload!;
}

export async function listStructuredDataPages(websiteId: string, auditId: string, p: SdListParams, signal?: AbortSignal): Promise<PagedResult<SdPage>> {
  const { data } = await api.get<ApiResponse<PagedResult<SdPage>>>(`${base(websiteId, auditId)}/pages`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

export async function listStructuredDataEntities(websiteId: string, auditId: string, p: SdListParams, signal?: AbortSignal): Promise<PagedResult<SdEntity>> {
  const { data } = await api.get<ApiResponse<PagedResult<SdEntity>>>(`${base(websiteId, auditId)}/entities`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

/// GAP-07: backend-generated CSV of the whole filtered tab (not the visible page). The filename comes from Content-Disposition.
export async function exportStructuredData(websiteId: string, auditId: string, p: SdExportParams): Promise<SdExportResult> {
  const { scope, ...filters } = p;
  const res = await api.get<Blob>(`${base(websiteId, auditId)}/export`, { params: { ...toParams(filters), scope }, responseType: 'blob' });
  const disposition = String(res.headers?.['content-disposition'] ?? '');
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)?.[1];
  return { blob: res.data, filename: name ? decodeURIComponent(name) : `structured-data-${scope}.csv` };
}

export async function getStructuredDataEntity(websiteId: string, auditId: string, entityId: string, signal?: AbortSignal): Promise<SdEntityDetail> {
  const { data } = await api.get<ApiResponse<SdEntityDetail>>(`${base(websiteId, auditId)}/entities/${entityId}`, withSignal(signal));
  return data.payload!;
}
