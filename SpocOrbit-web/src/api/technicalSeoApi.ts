import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type { OnPageStatusResult, OnPageStatusUpdate } from '../types/issueStatus';
import type {
  CanonicalRow, IndexabilityRow, RedirectRow, ResponseHeaderRow, RobotsRow, RunRuleEngineResponse, TechExportParams, TechExportResult,
  TechnicalFinding, TechnicalListParams, TechnicalRule, TechnicalRun, TechnicalSummary, TechnicalTrendPoint, UpdateRuleRequest,
} from '../types/technicalSeo';

// DG-ON-004: Technical SEO & Indexability, nested under the website like the other On-Page endpoints (draft BE-ON-004 contract).
const site = (websiteId: string) => `/v1/websites/${websiteId}/technical-seo`;
const audit = (websiteId: string, auditId: string) => `/v1/websites/${websiteId}/audits/${auditId}/technical-seo`;

/// Empty filter values are dropped so they are not sent as `search=`.
const toParams = (p: Partial<TechnicalListParams>) => ({
  pageNumber: p.pageNumber, pageSize: p.pageSize, search: p.search || undefined, status: p.status || undefined,
  severity: p.severity || undefined, category: p.category || undefined, sortBy: p.sortBy,
  sortDirection: p.sortBy ? p.sortDirection : undefined,
});

export async function getTechnicalSummary(websiteId: string, auditId: string): Promise<TechnicalSummary> {
  const { data } = await api.get<ApiResponse<TechnicalSummary>>(`${audit(websiteId, auditId)}/summary`);
  return data.payload!;
}

/// `idempotencyKey` is sent as `Idempotency-Key`. 409 = audit not completed or an evaluation is already queued.
export async function runRuleEngine(websiteId: string, auditId: string, idempotencyKey?: string): Promise<RunRuleEngineResponse> {
  const { data } = await api.post<ApiResponse<RunRuleEngineResponse>>(
    `${audit(websiteId, auditId)}/evaluations`,
    {},
    idempotencyKey ? { headers: { 'Idempotency-Key': idempotencyKey } } : undefined,
  );
  return data.payload!;
}

export async function listTechnicalFindings(websiteId: string, auditId: string, p: TechnicalListParams): Promise<PagedResult<TechnicalFinding>> {
  const { data } = await api.get<ApiResponse<PagedResult<TechnicalFinding>>>(`${audit(websiteId, auditId)}/findings`, { params: toParams(p) });
  return data.payload!;
}

/// GAP-24: the unified status of the finding's rule across the website, or IgnoredThisRun for this audit only. Resolved is not accepted (422).
export async function updateTechnicalFindingStatus(websiteId: string, auditId: string, findingId: string, body: OnPageStatusUpdate): Promise<OnPageStatusResult> {
  const { data } = await api.patch<ApiResponse<OnPageStatusResult>>(`${audit(websiteId, auditId)}/findings/${findingId}/status`, body);
  return data.payload!;
}

export async function listIndexability(websiteId: string, auditId: string, p: TechnicalListParams): Promise<PagedResult<IndexabilityRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<IndexabilityRow>>>(`${audit(websiteId, auditId)}/indexability`, { params: toParams(p) });
  return data.payload!;
}

export async function listCanonicals(websiteId: string, auditId: string, p: TechnicalListParams): Promise<PagedResult<CanonicalRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<CanonicalRow>>>(`${audit(websiteId, auditId)}/canonicals`, { params: toParams(p) });
  return data.payload!;
}

export async function listRedirects(websiteId: string, auditId: string, p: TechnicalListParams): Promise<PagedResult<RedirectRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<RedirectRow>>>(`${audit(websiteId, auditId)}/redirects`, { params: toParams(p) });
  return data.payload!;
}

export async function listRobots(websiteId: string, auditId: string, p: TechnicalListParams): Promise<PagedResult<RobotsRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<RobotsRow>>>(`${audit(websiteId, auditId)}/robots`, { params: toParams(p) });
  return data.payload!;
}

export async function listResponseHeaders(websiteId: string, auditId: string, p: TechnicalListParams): Promise<PagedResult<ResponseHeaderRow>> {
  const { data } = await api.get<ApiResponse<PagedResult<ResponseHeaderRow>>>(`${audit(websiteId, auditId)}/response-headers`, { params: toParams(p) });
  return data.payload!;
}

export async function listTechnicalRuns(websiteId: string, limit = 5): Promise<TechnicalRun[]> {
  const { data } = await api.get<ApiResponse<TechnicalRun[]>>(`${site(websiteId)}/runs`, { params: { limit } });
  return data.payload!;
}

export async function getTechnicalTrends(websiteId: string, limit = 6): Promise<TechnicalTrendPoint[]> {
  const { data } = await api.get<ApiResponse<TechnicalTrendPoint[]>>(`${site(websiteId)}/trends`, { params: { limit } });
  return data.payload!;
}

export async function listTechnicalRules(websiteId: string): Promise<TechnicalRule[]> {
  const { data } = await api.get<ApiResponse<TechnicalRule[]>>(`${site(websiteId)}/rules`);
  return data.payload!;
}

/// GAP-05: backend-generated CSV of the whole filtered tab (not the visible page). The filename comes from Content-Disposition.
export async function exportTechnicalSeo(websiteId: string, auditId: string, p: TechExportParams): Promise<TechExportResult> {
  const { scope, ...filters } = p;
  const res = await api.get<Blob>(`${audit(websiteId, auditId)}/export`, { params: { ...toParams(filters), scope }, responseType: 'blob' });
  const disposition = String(res.headers?.['content-disposition'] ?? '');
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)?.[1];
  return { blob: res.data, filename: name ? decodeURIComponent(name) : `technical-seo-${scope}.csv` };
}

/// Only severity and enabled can be changed; the rule code is fixed.
export async function updateTechnicalRule(websiteId: string, code: string, body: UpdateRuleRequest): Promise<TechnicalRule> {
  const { data } = await api.put<ApiResponse<TechnicalRule>>(`${site(websiteId)}/rules/${encodeURIComponent(code)}`, body);
  return data.payload!;
}
