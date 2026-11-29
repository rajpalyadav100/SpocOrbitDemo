import { api } from './client';
import { paging } from './dateRange';
import type { ApiResponse, PagedResult } from '../types';
import type { ArCleanupRun, ArCleanupStatus, ArHistoryParams, ArPolicy, ArSaveRequest } from '../types/auditRetention';

// DG-ON-013-F2: audit retention policy and cleanup monitoring (BE-ON-013-F2: AuditRetentionController, OrgAdmin only).
// The website route reads the policy that applies to the website and saves a website override.
const base = (websiteId: string) => `/v1/websites/${websiteId}/audit-retention`;

const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

export async function getRetentionPolicy(websiteId: string, signal?: AbortSignal): Promise<ArPolicy> {
  const { data } = await api.get<ApiResponse<ArPolicy>>(base(websiteId), withSignal(signal));
  return data.payload!;
}

export async function saveRetentionPolicy(websiteId: string, request: ArSaveRequest): Promise<ArPolicy> {
  const { data } = await api.put<ApiResponse<ArPolicy>>(base(websiteId), request);
  return data.payload!;
}

export async function getCleanupStatus(websiteId: string, signal?: AbortSignal): Promise<ArCleanupStatus> {
  const { data } = await api.get<ApiResponse<ArCleanupStatus>>(`${base(websiteId)}/cleanup-status`, withSignal(signal));
  return data.payload!;
}

export async function listCleanupHistory(websiteId: string, p: ArHistoryParams, signal?: AbortSignal): Promise<PagedResult<ArCleanupRun>> {
  const { data } = await api.get<ApiResponse<PagedResult<ArCleanupRun>>>(`${base(websiteId)}/cleanup-history`, { params: paging(p), ...withSignal(signal) });
  return data.payload!;
}
