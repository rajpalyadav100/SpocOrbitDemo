import { api } from './client';
import { clean, paging } from './dateRange';
import type { ApiResponse, PagedResult } from '../types';
import type { OprFormat } from '../types/onPageReport';
import type { OprExport, OprExportListParams, OprExportStatusInfo } from '../types/onPageExport';

// DG-ON-014 (FE, Flow 2): exports of an On-Page report (`/v1/on-page-seo/exports...`, `POST reports/{id}/exports`). The list is the queue; `history` also lists archived.
const base = '/v1/on-page-seo';
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

/** Queues an export (the server answers 202). `idempotencyKey` makes a retried request safe. */
export async function createOnPageExport(reportId: string, format: OprFormat, idempotencyKey: string, dataset?: string): Promise<OprExport> {
  const { data } = await api.post<ApiResponse<OprExport>>(`${base}/reports/${reportId}/exports`, { format, dataset }, { headers: { 'Idempotency-Key': idempotencyKey } });
  return data.payload!;
}

export async function listOnPageExports(p: OprExportListParams, signal?: AbortSignal): Promise<PagedResult<OprExport>> {
  const { rangeDays, history, ...rest } = p;
  const from = rangeDays ? new Date(Date.now() - rangeDays * 86_400_000).toISOString() : undefined;
  const { data } = await api.get<ApiResponse<PagedResult<OprExport>>>(`${base}/exports${history ? '/history' : ''}`, { params: clean({ ...paging(rest), from }), ...withSignal(signal) });
  return data.payload!;
}

export async function getOnPageExport(exportId: string, signal?: AbortSignal): Promise<OprExport> {
  const { data } = await api.get<ApiResponse<OprExport>>(`${base}/exports/${exportId}`, withSignal(signal));
  return data.payload!;
}

export async function getOnPageExportStatus(exportId: string, signal?: AbortSignal): Promise<OprExportStatusInfo> {
  const { data } = await api.get<ApiResponse<OprExportStatusInfo>>(`${base}/exports/${exportId}/status`, withSignal(signal));
  return data.payload!;
}

/** Authorized download: the file is streamed through the API (no storage path or public URL reaches the browser). */
export async function downloadOnPageExport(exportId: string): Promise<{ blob: Blob; filename: string }> {
  const res = await api.get<Blob>(`${base}/exports/${exportId}/download`, { responseType: 'blob' });
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(String(res.headers?.['content-disposition'] ?? ''));
  return { blob: res.data, filename: match ? decodeURIComponent(match[1]) : 'on-page-report-export' };
}

/** Deletes or archives the export according to the server's retention policy. */
export async function deleteOnPageExport(exportId: string): Promise<void> {
  await api.delete(`${base}/exports/${exportId}`);
}

/** Queues a new export from a failed one. */
export async function retryOnPageExport(exportId: string): Promise<OprExport> {
  const { data } = await api.post<ApiResponse<OprExport>>(`${base}/exports/${exportId}/retry`);
  return data.payload!;
}

/** Cancels a queued or running export (idempotent). */
export async function cancelOnPageExport(exportId: string): Promise<OprExport> {
  const { data } = await api.post<ApiResponse<OprExport>>(`${base}/exports/${exportId}/cancel`);
  return data.payload!;
}

/** Authorized download of the file generated with the report itself. */
export async function downloadOnPageReportFile(reportId: string): Promise<{ blob: Blob; filename: string }> {
  const res = await api.get<Blob>(`${base}/reports/${reportId}/download`, { responseType: 'blob' });
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(String(res.headers?.['content-disposition'] ?? ''));
  return { blob: res.data, filename: match ? decodeURIComponent(match[1]) : 'on-page-report' };
}
