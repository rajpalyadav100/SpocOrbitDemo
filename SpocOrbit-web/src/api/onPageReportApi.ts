import { api } from './client';
import { clean, paging } from './dateRange';
import type { ApiResponse, PagedResult } from '../types';
import type {
  OprConfiguration, OprListParams, OprOverview, OprPreview, OprReport, OprReportRequest, OprReportType, OprSection, OprSectionKey, OprShareResult, OprStatusInfo, OprValidationResult,
} from '../types/onPageReport';

// DG-ON-014 (FE, Flow 1): On-Page SEO reports (BE: OnPageReportsController, `/v1/on-page-seo/reports`). The website travels as `websiteId`.
const base = '/v1/on-page-seo/reports';
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

export async function listOnPageReportTypes(signal?: AbortSignal): Promise<OprReportType[]> {
  const { data } = await api.get<ApiResponse<OprReportType[]>>(`${base}/types`, withSignal(signal));
  return data.payload!;
}

export async function getOnPageReportConfiguration(signal?: AbortSignal): Promise<OprConfiguration> {
  const { data } = await api.get<ApiResponse<OprConfiguration>>(`${base}/configuration`, withSignal(signal));
  return data.payload!;
}

/** An invalid configuration is rejected with a 4xx (the server message is shown); a valid one returns warnings. */
export async function validateOnPageReport(request: OprReportRequest): Promise<OprValidationResult> {
  const { data } = await api.post<ApiResponse<OprValidationResult>>(`${base}/validate`, clean({ ...request }));
  return data.payload!;
}

/** The server answers 202 and queues the report. `idempotencyKey` makes a retried request safe (a repeat returns the same report). */
export async function createOnPageReport(request: OprReportRequest, idempotencyKey: string): Promise<OprReport> {
  const { data } = await api.post<ApiResponse<OprReport>>(base, clean({ ...request }), { headers: { 'Idempotency-Key': idempotencyKey } });
  return data.payload!;
}

export async function listOnPageReports(p: OprListParams, signal?: AbortSignal): Promise<PagedResult<OprReport>> {
  const { rangeDays, ...rest } = p;
  const from = rangeDays ? new Date(Date.now() - rangeDays * 86_400_000).toISOString() : undefined;
  const { data } = await api.get<ApiResponse<PagedResult<OprReport>>>(base, { params: clean({ ...paging(rest), from }), ...withSignal(signal) });
  return data.payload!;
}

export async function getOnPageReport(reportId: string, signal?: AbortSignal): Promise<OprReport> {
  const { data } = await api.get<ApiResponse<OprReport>>(`${base}/${reportId}`, withSignal(signal));
  return data.payload!;
}

export async function getOnPageReportStatus(reportId: string, signal?: AbortSignal): Promise<OprStatusInfo> {
  const { data } = await api.get<ApiResponse<OprStatusInfo>>(`${base}/${reportId}/status`, withSignal(signal));
  return data.payload!;
}

export async function getOnPageReportPreview(reportId: string, signal?: AbortSignal): Promise<OprPreview> {
  const { data } = await api.get<ApiResponse<OprPreview>>(`${base}/${reportId}/preview`, withSignal(signal));
  return data.payload!;
}

/** One section on its own (not paged, no filters). The viewer uses the preview; this is for a single-section refresh. */
export async function getOnPageReportSection(reportId: string, key: OprSectionKey, signal?: AbortSignal): Promise<OprSection> {
  const { data } = await api.get<ApiResponse<OprSection>>(`${base}/${reportId}/sections/${key}`, withSignal(signal));
  return data.payload!;
}

/** Report Center cards: reports by state and export downloads for the optional website and period. */
export async function getOnPageReportOverview(p: { websiteId?: string; rangeDays?: number }, signal?: AbortSignal): Promise<OprOverview> {
  const from = p.rangeDays ? new Date(Date.now() - p.rangeDays * 86_400_000).toISOString() : undefined;
  const { data } = await api.get<ApiResponse<OprOverview>>(`${base}/overview`, { params: clean({ websiteId: p.websiteId, from }), ...withSignal(signal) });
  return data.payload!;
}

/** Cancels a queued or running report (idempotent); a finished report is rejected with 409. */
export async function cancelOnPageReport(reportId: string): Promise<OprReport> {
  const { data } = await api.post<ApiResponse<OprReport>>(`${base}/${reportId}/cancel`);
  return data.payload!;
}

/** Emails a link to a completed report to teammates (organization members only). */
export async function shareOnPageReport(reportId: string, recipients: string[], message?: string): Promise<OprShareResult> {
  const { data } = await api.post<ApiResponse<OprShareResult>>(`${base}/${reportId}/share`, clean({ recipients, message }));
  return data.payload!;
}
