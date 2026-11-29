import { api } from './client';
import type { ApiResponse } from '../types';
import type { OnPageUsageSnapshot } from '../types/billing';

/** GAP-14: On-Page usage against the plan limits (crawled pages, performance, AI, reports, CMS, keyword mappings). */
export async function getOnPageUsage(): Promise<OnPageUsageSnapshot> {
  const { data } = await api.get<ApiResponse<OnPageUsageSnapshot>>('/v1/onpage/usage');
  return data.payload!;
}
