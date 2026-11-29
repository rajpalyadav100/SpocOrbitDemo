import { api } from './client';
import type { ApiResponse } from '../types';
import type {
  FixRecommendation, FixAuditAction, ReviewMark, FixCenterSummary, FixGroupFilters, FixGroupListItem, FixGroupDetail,
  FixPage, ReviewMarkListItem, FixActivity,
} from '../types/fixes';
import type { ProblemSource } from '../types/problems';

export async function getFixRecommendation(source: ProblemSource, findingId: string): Promise<FixRecommendation> {
  const { data } = await api.get<ApiResponse<FixRecommendation>>(`/v1/problems/${source}/${findingId}/fix`);
  return data.payload!;
}

/// Records a user action against a fix (Copied/MarkedForReview/Dismissed/Viewed) — every call is
/// audit-logged server-side. MarkedForReview/Dismissed also update the fix's review status.
export async function recordFixAction(
  fixId: string,
  action: FixAuditAction,
  metadata?: string,
): Promise<FixRecommendation> {
  const { data } = await api.post<ApiResponse<FixRecommendation>>(`/v1/fixes/${fixId}/actions`, { action, metadata });
  return data.payload!;
}

/// BE-FIX-001: tells the server a code example was copied (audited without the code itself).
export async function recordFixCopy(
  source: ProblemSource,
  findingId: string,
  recommendationId: string,
  codeExampleId: string,
): Promise<void> {
  await api.post(`/v1/problems/${source}/${findingId}/fix/copy-events`, { recommendationId, codeExampleId });
}

/// Marks the fix for review (or updates the mark: pass the mark's eTag so a concurrent change is detected).
export async function markForReview(
  source: ProblemSource,
  findingId: string,
  body: { note?: string; assigneeUserId?: string },
  eTag?: string,
): Promise<ReviewMark> {
  const { data } = await api.put<ApiResponse<ReviewMark>>(`/v1/problems/${source}/${findingId}/review-mark`, body, {
    headers: eTag ? { 'If-Match': `"${eTag}"` } : undefined,
  });
  return data.payload!;
}

export async function clearReviewMark(source: ProblemSource, findingId: string, eTag: string): Promise<void> {
  await api.delete(`/v1/problems/${source}/${findingId}/review-mark`, { headers: { 'If-Match': `"${eTag}"` } });
}

// ---- FE-FIX-001: Fix Center ----

const clean = <T extends object>(params: T) =>
  Object.fromEntries(Object.entries(params).filter(([, v]) => v !== undefined && v !== '' && v !== null));

export async function getFixCenterSummary(websiteId?: string): Promise<FixCenterSummary> {
  const { data } = await api.get<ApiResponse<FixCenterSummary>>('/v1/fix-center/summary', { params: clean({ websiteId }) });
  return data.payload!;
}

export async function listFixGroups(filters: FixGroupFilters, signal?: AbortSignal): Promise<FixPage<FixGroupListItem>> {
  const { data } = await api.get<ApiResponse<FixPage<FixGroupListItem>>>('/v1/fix-center/groups', { params: clean(filters), signal });
  return data.payload!;
}

export async function getFixGroup(ruleCode: string, websiteId?: string, page = 1, signal?: AbortSignal): Promise<FixGroupDetail> {
  const { data } = await api.get<ApiResponse<FixGroupDetail>>(`/v1/fix-center/groups/${encodeURIComponent(ruleCode)}`, {
    params: clean({ websiteId, page }), signal,
  });
  return data.payload!;
}

export async function listReviewMarks(
  filters: { websiteId?: string; assignee?: string; page?: number },
  signal?: AbortSignal,
): Promise<FixPage<ReviewMarkListItem>> {
  const { data } = await api.get<ApiResponse<FixPage<ReviewMarkListItem>>>('/v1/fix-center/review-marks', {
    params: clean({ ...filters, state: 'MarkedForReview' }), signal,
  });
  return data.payload!;
}

export async function listFixActivity(source: ProblemSource, findingId: string, page = 1): Promise<FixPage<FixActivity>> {
  const { data } = await api.get<ApiResponse<FixPage<FixActivity>>>(`/v1/problems/${source}/${findingId}/fix/activity`, {
    params: { page },
  });
  return data.payload!;
}
