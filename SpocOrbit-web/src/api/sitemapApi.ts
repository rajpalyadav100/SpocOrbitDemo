import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type { OnPageStatusResult, OnPageStatusUpdate } from '../types/issueStatus';
import type {
  SmComparison, SmExportParams, SmExportResult, SmIssue, SmIssueDetail, SmListParams, SmRunResult, SmSitemap, SmSitemapDetail, SmSitemapSource, SmSummary, SmUrl,
} from '../types/sitemap';

// FE-ON-008: Sitemap & Indexability Validation (BE-ON-008 SitemapsController), nested under the audit like the other On-Page analyses.
const base = (websiteId: string, auditId: string) => `/v1/websites/${websiteId}/audits/${auditId}/sitemaps`;

const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

/// Empty filter values are dropped so they are not sent as `search=`. The backend's paging parameter is `page`.
const toParams = (p: Partial<SmListParams>) => ({
  page: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, type: p.type || undefined, status: p.status || undefined,
  discovery: p.discovery || undefined, severity: p.severity || undefined, ruleCode: p.ruleCode || undefined, indexability: p.indexability || undefined,
  canonicalStatus: p.canonicalStatus || undefined, foundInCrawl: p.foundInCrawl || undefined,
});

export async function getSitemapSummary(websiteId: string, auditId: string, signal?: AbortSignal): Promise<SmSummary> {
  const { data } = await api.get<ApiResponse<SmSummary>>(`${base(websiteId, auditId)}/summary`, withSignal(signal));
  return data.payload!;
}

/// Sitemap URLs versus crawled pages; the counts are the backend's, never derived from page data. Crawl-based counts are null when there is no crawl data.
export async function getSitemapComparison(websiteId: string, auditId: string, signal?: AbortSignal): Promise<SmComparison> {
  const { data } = await api.get<ApiResponse<SmComparison>>(`${base(websiteId, auditId)}/comparison`, withSignal(signal));
  return data.payload!;
}

/// Queues the validation of the whole audit (202). 409 = audit not completed. A run already queued/running comes back with `alreadyInProgress`.
/// The backend has no per-sitemap revalidation, so Run Analysis and Revalidate are the same call.
export async function runSitemapValidation(websiteId: string, auditId: string): Promise<SmRunResult> {
  const { data } = await api.post<ApiResponse<SmRunResult>>(`${base(websiteId, auditId)}/validate`, {});
  return data.payload!;
}

export async function listSitemaps(websiteId: string, auditId: string, p: SmListParams, signal?: AbortSignal): Promise<PagedResult<SmSitemap>> {
  const { data } = await api.get<ApiResponse<PagedResult<SmSitemap>>>(base(websiteId, auditId), { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

/** Design gap 7: the stored XML of one sitemap file. */
export async function getSitemapSource(websiteId: string, auditId: string, sitemapId: string, signal?: AbortSignal): Promise<SmSitemapSource> {
  const { data } = await api.get<ApiResponse<SmSitemapSource>>(`${base(websiteId, auditId)}/${sitemapId}/source`, withSignal(signal));
  return data.payload!;
}

export async function getSitemap(websiteId: string, auditId: string, sitemapId: string, signal?: AbortSignal): Promise<SmSitemapDetail> {
  const { data } = await api.get<ApiResponse<SmSitemapDetail>>(`${base(websiteId, auditId)}/${sitemapId}`, withSignal(signal));
  return data.payload!;
}

/// URLs of ONE sitemap; the backend has no audit-wide URL list.
export async function listSitemapUrls(websiteId: string, auditId: string, sitemapId: string, p: SmListParams, signal?: AbortSignal): Promise<PagedResult<SmUrl>> {
  const { data } = await api.get<ApiResponse<PagedResult<SmUrl>>>(`${base(websiteId, auditId)}/${sitemapId}/urls`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

export async function listSitemapIssues(websiteId: string, auditId: string, p: SmListParams, signal?: AbortSignal): Promise<PagedResult<SmIssue>> {
  const { data } = await api.get<ApiResponse<PagedResult<SmIssue>>>(`${base(websiteId, auditId)}/issues`, { params: toParams(p), ...withSignal(signal) });
  return data.payload!;
}

/// GAP-06: backend-generated CSV of the whole filtered tab (not the visible page). The filename comes from Content-Disposition.
export async function exportSitemaps(websiteId: string, auditId: string, p: SmExportParams): Promise<SmExportResult> {
  const { scope, sitemapId, ...filters } = p;
  const res = await api.get<Blob>(`${base(websiteId, auditId)}/export`, { params: { ...toParams(filters), scope, sitemapId }, responseType: 'blob' });
  const disposition = String(res.headers?.['content-disposition'] ?? '');
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)?.[1];
  return { blob: res.data, filename: name ? decodeURIComponent(name) : `sitemaps-${scope}.csv` };
}

/// The detail carries the rule, the first affected URLs (not paged) and the evidence.
/// GAP-24: the unified status of the rule across the website, or IgnoredThisRun for this audit only. Resolved is not accepted (422).
export async function updateSitemapIssueStatus(websiteId: string, auditId: string, issueId: string, body: OnPageStatusUpdate): Promise<OnPageStatusResult> {
  const { data } = await api.patch<ApiResponse<OnPageStatusResult>>(`${base(websiteId, auditId)}/issues/${issueId}/status`, body);
  return data.payload!;
}

export async function getSitemapIssue(websiteId: string, auditId: string, issueId: string, signal?: AbortSignal): Promise<SmIssueDetail> {
  const { data } = await api.get<ApiResponse<SmIssueDetail>>(`${base(websiteId, auditId)}/issues/${issueId}`, withSignal(signal));
  return data.payload!;
}
