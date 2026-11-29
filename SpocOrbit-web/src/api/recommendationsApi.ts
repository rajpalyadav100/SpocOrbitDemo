import { api } from './client';
import type { ApiResponse, PagedResult } from '../types';
import type {
  AiGenerateRequest, AiGenerateResult, AiUsageDetail, AiUsageHistoryItem, AiUsageHistoryParams, RecActivity, RecBulkRequest, RecBulkResult, RecDetail,
  RecEvidence, RecFinding, RecInput, RecListItem, RecListParams, RecOverview, RecSettings, RecStatus, RecVersion, RecVersionCompare,
} from '../types/recommendations';

// FE-ON-011: Page Optimization Recommendations against the (assumed) BE-ON-011 / BE-ON-012 API, website-scoped:
//   /v1/websites/{websiteId}/recommendations ...   (overview, list, CRUD, status actions, bulk, evidence, issues, versions)
//   /v1/websites/{websiteId}/recommendations/ai/... (generate, explain, usage)
//   /v1/websites/{websiteId}/recommendations/settings
// Approving, dismissing or restoring only changes SpocOrbit's own records; nothing here publishes content to a website.
// `Idempotency-Key` is passed in by the caller (one key per user action) so a retried write is safe.

const base = (websiteId: string) => `/v1/websites/${websiteId}/recommendations`;
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});
const idem = (key?: string) => (key ? { headers: { 'Idempotency-Key': key } } : {});

/** Empty filter values are dropped so they are not sent as `search=`. This backend's paging parameter is `pageNumber`. */
const clean = <T extends object>(p: T): Partial<T> =>
  Object.fromEntries(Object.entries(p).filter(([, v]) => v !== undefined && v !== '')) as Partial<T>;

// ---- read ----

export async function getRecommendationsOverview(websiteId: string, auditId?: string, signal?: AbortSignal): Promise<RecOverview> {
  const { data } = await api.get<ApiResponse<RecOverview>>(`${base(websiteId)}/overview`, { params: clean({ auditId }), ...withSignal(signal) });
  return data.payload!;
}

export async function listRecommendations(websiteId: string, params: RecListParams, signal?: AbortSignal): Promise<PagedResult<RecListItem>> {
  const { data } = await api.get<ApiResponse<PagedResult<RecListItem>>>(base(websiteId), { params: clean(params), ...withSignal(signal) });
  return data.payload!;
}

export async function getRecommendation(websiteId: string, id: string, signal?: AbortSignal): Promise<RecDetail> {
  const { data } = await api.get<ApiResponse<RecDetail>>(`${base(websiteId)}/${id}`, withSignal(signal));
  return data.payload!;
}

export async function getRecommendationEvidence(websiteId: string, id: string, signal?: AbortSignal): Promise<RecEvidence> {
  const { data } = await api.get<ApiResponse<RecEvidence>>(`${base(websiteId)}/${id}/evidence`, withSignal(signal));
  return data.payload!;
}

export async function listRecommendationIssues(websiteId: string, id: string, signal?: AbortSignal): Promise<RecFinding[]> {
  const { data } = await api.get<ApiResponse<RecFinding[]>>(`${base(websiteId)}/${id}/related-issues`, withSignal(signal));
  return data.payload ?? [];
}

export async function listRecommendationVersions(websiteId: string, id: string, signal?: AbortSignal): Promise<RecVersion[]> {
  const { data } = await api.get<ApiResponse<RecVersion[]>>(`${base(websiteId)}/${id}/versions`, withSignal(signal));
  return data.payload ?? [];
}

export async function getRecommendationVersion(websiteId: string, id: string, versionId: string, signal?: AbortSignal): Promise<RecVersion> {
  const { data } = await api.get<ApiResponse<RecVersion>>(`${base(websiteId)}/${id}/versions/${versionId}`, withSignal(signal));
  return data.payload!;
}

export async function listRecommendationActivity(websiteId: string, id: string, signal?: AbortSignal): Promise<RecActivity[]> {
  const { data } = await api.get<ApiResponse<RecActivity[]>>(`${base(websiteId)}/${id}/activity`, withSignal(signal));
  return data.payload ?? [];
}

/** Evidence and related issues for a page that has no recommendation yet (the create form). */
export async function getPageEvidence(websiteId: string, pageUrl: string, auditId?: string, signal?: AbortSignal): Promise<RecEvidence> {
  const { data } = await api.get<ApiResponse<RecEvidence>>(`${base(websiteId)}/evidence`, { params: clean({ pageUrl, auditId }), ...withSignal(signal) });
  return data.payload!;
}

// ---- write ----

export async function createRecommendation(websiteId: string, input: RecInput, idempotencyKey?: string): Promise<RecDetail> {
  const { data } = await api.post<ApiResponse<RecDetail>>(base(websiteId), input, idem(idempotencyKey));
  return data.payload!;
}

export async function updateRecommendation(websiteId: string, id: string, input: RecInput): Promise<RecDetail> {
  const { data } = await api.put<ApiResponse<RecDetail>>(`${base(websiteId)}/${id}`, input);
  return data.payload!;
}

export async function generateRuleRecommendations(websiteId: string, auditId: string, idempotencyKey?: string): Promise<{ created: number }> {
  const { data } = await api.post<ApiResponse<{ created: number }>>(`${base(websiteId)}/generate-rules`, { auditId }, idem(idempotencyKey));
  return data.payload!;
}

/** Approve, dismiss, review and complete only change the recommendation's status in SpocOrbit. */
export async function approveRecommendation(websiteId: string, id: string, createFixTask = false): Promise<RecDetail> {
  const { data } = await api.post<ApiResponse<RecDetail>>(`${base(websiteId)}/${id}/approve`, { createFixTask });
  return data.payload!;
}

export async function dismissRecommendation(websiteId: string, id: string): Promise<RecDetail> {
  const { data } = await api.post<ApiResponse<RecDetail>>(`${base(websiteId)}/${id}/dismiss`, {});
  return data.payload!;
}

export async function reviewRecommendation(websiteId: string, id: string, status: RecStatus): Promise<RecDetail> {
  const { data } = await api.post<ApiResponse<RecDetail>>(`${base(websiteId)}/${id}/review`, { status });
  return data.payload!;
}

export async function completeRecommendation(websiteId: string, id: string): Promise<RecDetail> {
  const { data } = await api.post<ApiResponse<RecDetail>>(`${base(websiteId)}/${id}/complete`, {});
  return data.payload!;
}

/** The server records the copy and returns the text to put on the clipboard. */
export async function copyRecommendationSuggestion(websiteId: string, id: string): Promise<string> {
  const { data } = await api.post<ApiResponse<{ text: string }>>(`${base(websiteId)}/${id}/copy`, {});
  return data.payload!.text;
}

export async function bulkRecommendationAction(websiteId: string, request: RecBulkRequest, idempotencyKey?: string): Promise<RecBulkResult> {
  const { data } = await api.post<ApiResponse<RecBulkResult>>(`${base(websiteId)}/bulk-actions`, request, idem(idempotencyKey));
  return data.payload!;
}

export async function compareRecommendationVersions(websiteId: string, id: string, fromVersionId: string, toVersionId: string): Promise<RecVersionCompare> {
  const { data } = await api.post<ApiResponse<RecVersionCompare>>(`${base(websiteId)}/${id}/versions/compare`, { fromVersionId, toVersionId });
  return data.payload!;
}

/** Creates a NEW version from the chosen one; history is never overwritten. */
export async function restoreRecommendationVersion(websiteId: string, id: string, versionId: string, idempotencyKey?: string): Promise<RecDetail> {
  const { data } = await api.post<ApiResponse<RecDetail>>(`${base(websiteId)}/${id}/versions/${versionId}/restore`, {}, idem(idempotencyKey));
  return data.payload!;
}

// ---- AI (through the backend's AI Gateway only) ----

export async function generateAiSuggestion(websiteId: string, request: AiGenerateRequest, idempotencyKey?: string): Promise<AiGenerateResult> {
  const { data } = await api.post<ApiResponse<AiGenerateResult>>(`${base(websiteId)}/ai/generate`, request, idem(idempotencyKey));
  return data.payload!;
}

export async function explainAiSuggestion(websiteId: string, id: string): Promise<string> {
  const { data } = await api.post<ApiResponse<{ explanation: string }>>(`${base(websiteId)}/${id}/ai/explain`, {});
  return data.payload!.explanation;
}

export async function getAiUsage(websiteId: string, signal?: AbortSignal): Promise<AiUsageDetail> {
  const { data } = await api.get<ApiResponse<AiUsageDetail>>(`${base(websiteId)}/ai/usage`, withSignal(signal));
  return data.payload!;
}

export async function listAiUsageHistory(websiteId: string, params: AiUsageHistoryParams, signal?: AbortSignal): Promise<PagedResult<AiUsageHistoryItem>> {
  const { data } = await api.get<ApiResponse<PagedResult<AiUsageHistoryItem>>>(`${base(websiteId)}/ai/usage/history`, { params: clean(params), ...withSignal(signal) });
  return data.payload!;
}

// ---- settings ----

export async function getRecommendationSettings(websiteId: string, signal?: AbortSignal): Promise<RecSettings> {
  const { data } = await api.get<ApiResponse<RecSettings>>(`${base(websiteId)}/settings`, withSignal(signal));
  return data.payload!;
}

export async function saveRecommendationSettings(websiteId: string, settings: RecSettings): Promise<RecSettings> {
  const { data } = await api.put<ApiResponse<RecSettings>>(`${base(websiteId)}/settings`, settings);
  return data.payload!;
}

// ---- export ----

/** CSV of the current filters. The file name comes from `Content-Disposition`, else a default. */
export async function exportRecommendations(websiteId: string, params: Omit<RecListParams, 'pageNumber' | 'pageSize'>): Promise<{ blob: Blob; filename: string }> {
  const res = await api.get<Blob>(`${base(websiteId)}/export`, { params: clean(params), responseType: 'blob' });
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(String(res.headers?.['content-disposition'] ?? ''));
  return { blob: res.data, filename: match ? decodeURIComponent(match[1]) : 'recommendations.csv' };
}
