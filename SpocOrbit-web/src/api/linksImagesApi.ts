import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type {
  LiExportParams, LiExportResult, LiImageRow, LiIssue, LiIssueDetail, LiLinkRow, LiListParams, LiRunResult, LiStatusResult, LiStatusUpdate, LiSummary,
} from '../types/linksImages';

// DG-ON-007: Internal Link and Image Analysis (BE-ON-007 LinksImagesController), nested under the audit like the other On-Page analyses.
const base = (websiteId: string, auditId: string) => `/v1/websites/${websiteId}/audits/${auditId}/links-images`;

const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

/// Empty filter values are dropped so they are not sent as `search=`. The backend's paging parameter is `page`.
const toParams = (p: Partial<LiListParams>) => ({
  page: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, type: p.type || undefined, status: p.status || undefined,
  severity: p.severity || undefined, category: p.category || undefined, ruleCode: p.ruleCode || undefined, linkType: p.linkType || undefined,
  redirecting: p.redirecting || undefined, altStatus: p.altStatus || undefined, format: p.format || undefined,
  validationStatus: p.validationStatus || undefined, issue: p.issue || undefined,
});

export async function getLinksImagesSummary(websiteId: string, auditId: string, signal?: AbortSignal): Promise<LiSummary> {
  const { data } = await api.get<ApiResponse<LiSummary>>(`${base(websiteId, auditId)}/summary`, withSignal(signal));
  return data.payload!;
}

/// Queues the analysis (202). 409 = audit not completed or no extracted page facts. A run already queued/running comes back with `alreadyInProgress`.
export async function runLinksImagesAnalysis(websiteId: string, auditId: string): Promise<LiRunResult> {
  const { data } = await api.post<ApiResponse<LiRunResult>>(`${base(websiteId, auditId)}/run`, {});
  return data.payload!;
}

/// Link and image issues share one endpoint (one row per rule); `type` picks which.
export async function listLinksImagesIssues(websiteId: string, auditId: string, p: LiListParams, signal?: AbortSignal): Promise<PagedResult<LiIssue>> {
  const { data } = await api.get<ApiResponse<PagedResult<LiIssue>>>(`${base(websiteId, auditId)}/issues`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

export async function listInternalLinks(websiteId: string, auditId: string, p: LiListParams, signal?: AbortSignal): Promise<PagedResult<LiLinkRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<LiLinkRow>>>(`${base(websiteId, auditId)}/internal-links`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

export async function listImages(websiteId: string, auditId: string, p: LiListParams, signal?: AbortSignal): Promise<PagedResult<LiImageRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<LiImageRow>>>(`${base(websiteId, auditId)}/images`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

/// The detail carries the rule, the first affected pages (not paged), the example and the history.
export async function getLinksImagesIssue(websiteId: string, auditId: string, issueId: string, signal?: AbortSignal): Promise<LiIssueDetail> {
  const { data } = await api.get<ApiResponse<LiIssueDetail>>(`${base(websiteId, auditId)}/issues/${issueId}`, withSignal(signal));
  return data.payload!;
}

/// Open or Ignored only (Resolved is rejected). The backend applies it to the rule for the whole website, including later audits.
export async function updateLinksImagesIssueStatus(websiteId: string, auditId: string, issueId: string, body: LiStatusUpdate): Promise<LiStatusResult> {
  const { data } = await api.patch<ApiResponse<LiStatusResult>>(`${base(websiteId, auditId)}/issues/${issueId}/status`, body);
  return data.payload!;
}

/// Backend-generated CSV of the whole filtered dataset (not the visible page); `scope` is issues, links or images. The filename comes from Content-Disposition.
export async function exportLinksImages(websiteId: string, auditId: string, p: LiExportParams): Promise<LiExportResult> {
  const { scope, ...filters } = p;
  const res = await api.get<Blob>(`${base(websiteId, auditId)}/export`, { params: { ...toParams(filters), scope }, responseType: 'blob' });
  const disposition = String(res.headers?.['content-disposition'] ?? '');
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)?.[1];
  return { blob: res.data, filename: name ? decodeURIComponent(name) : `links-images-${scope}.csv` };
}
