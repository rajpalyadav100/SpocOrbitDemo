import { api } from './client';
import type { ApiResponse } from '../types';
import type { VerificationRequestResult, VerificationRun, VerificationSupport } from '../types/verification';
import type { PagedResult, ProblemSource } from '../types/problems';

export function newIdempotencyKey(): string {
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}

/// BE-FIX-002: queues a verification (the server returns 202 right away). `Idempotency-Key` makes a retried request safe.
export async function requestVerification(source: ProblemSource, findingId: string, idempotencyKey = newIdempotencyKey()): Promise<VerificationRequestResult> {
  const { data } = await api.post<ApiResponse<VerificationRequestResult>>(
    `/v1/problems/${source}/${findingId}/verifications`,
    undefined,
    { headers: { 'Idempotency-Key': idempotencyKey } },
  );
  return data.payload!;
}

export async function getVerificationRun(runId: string, signal?: AbortSignal): Promise<VerificationRun> {
  const { data } = await api.get<ApiResponse<VerificationRun>>(`/v1/verifications/${runId}`, { signal });
  return data.payload!;
}

export async function getVerificationSupport(source: ProblemSource, findingId: string, signal?: AbortSignal): Promise<VerificationSupport> {
  const { data } = await api.get<ApiResponse<VerificationSupport>>(`/v1/problems/${source}/${findingId}/verification-support`, { signal });
  return data.payload!;
}

export async function getVerificationHistory(source: ProblemSource, findingId: string, page = 1, pageSize = 25): Promise<PagedResult<VerificationRun>> {
  const { data } = await api.get<ApiResponse<PagedResult<VerificationRun>>>(
    `/v1/problems/${source}/${findingId}/verifications`,
    { params: { page, pageSize } },
  );
  return data.payload!;
}
