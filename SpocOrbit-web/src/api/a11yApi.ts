import { api } from './client';
import type { ApiResponse } from '../types';
import type {
  A11yFinding, A11yFindingDetail, A11yFindingsResponse, A11yFilters, A11yRule, A11yScannedPagesResponse,
  A11ySummary, FindingStatus,
} from '../types/a11y';

export async function getA11yFindings(websiteId: string, filters: A11yFilters = {}): Promise<A11yFindingsResponse> {
  const { data } = await api.get<ApiResponse<A11yFindingsResponse>>(`/v1/websites/${websiteId}/accessibility/findings`, {
    params: { pageSize: 25, ...filters },
  });
  return data.payload!;
}

export async function getA11ySummary(websiteId: string, crawlJobId?: string): Promise<A11ySummary> {
  const { data } = await api.get<ApiResponse<A11ySummary>>(`/v1/websites/${websiteId}/accessibility/summary`, {
    params: { crawlJobId },
  });
  return data.payload!;
}

export async function getA11yFinding(websiteId: string, findingId: string): Promise<A11yFindingDetail> {
  const { data } = await api.get<ApiResponse<A11yFindingDetail>>(
    `/v1/websites/${websiteId}/accessibility/findings/${findingId}`,
  );
  return data.payload!;
}

export async function listA11yRules(): Promise<A11yRule[]> {
  const { data } = await api.get<ApiResponse<A11yRule[]>>('/v1/accessibility/rules');
  return data.payload ?? [];
}

export async function listA11yPages(
  websiteId: string,
  params: { crawlJobId?: string; status?: string; page?: number; pageSize?: number } = {},
): Promise<A11yScannedPagesResponse> {
  const { data } = await api.get<ApiResponse<A11yScannedPagesResponse>>(
    `/v1/websites/${websiteId}/accessibility/pages`,
    { params: { pageSize: 25, ...params } },
  );
  return data.payload!;
}

/// Marks a finding Resolved (fix applied) or Ignored (won't-fix / false positive). Re-opens
/// automatically if the crawler detects the same issue again on a later scan.
export async function updateA11yFindingStatus(
  websiteId: string,
  findingId: string,
  status: FindingStatus,
): Promise<A11yFinding> {
  const { data } = await api.patch<ApiResponse<A11yFinding>>(
    `/v1/websites/${websiteId}/accessibility/findings/${findingId}/status`,
    { status },
  );
  return data.payload!;
}
