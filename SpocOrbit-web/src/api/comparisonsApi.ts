import { api } from './client';
import type { ApiResponse } from '../types';
import type { ComparisonSummary, ComparisonDetail, ComparisonClassification } from '../types/comparisons';

export async function getComparisonHistory(websiteId: string, limit = 20): Promise<ComparisonSummary[]> {
  const { data } = await api.get<ApiResponse<ComparisonSummary[]>>(`/v1/websites/${websiteId}/comparisons`, {
    params: { limit },
  });
  return data.payload!;
}

export async function getComparisonDetail(
  websiteId: string,
  comparisonId: string,
  classification?: ComparisonClassification,
): Promise<ComparisonDetail> {
  const { data } = await api.get<ApiResponse<ComparisonDetail>>(`/v1/websites/${websiteId}/comparisons/${comparisonId}`, {
    params: classification ? { classification } : {},
  });
  return data.payload!;
}
