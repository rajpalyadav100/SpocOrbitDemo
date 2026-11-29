import { api } from './client';
import type { ApiResponse } from '../types';
import type {
  ProblemDashboardResponse,
  ProblemDetail,
  ProblemFilterOptions,
  ProblemFilters,
  ProblemOverview,
  ProblemSource,
} from '../types/problems';

// The API rejects search text shorter than 2 characters (PROBLEMS.SEARCH_LENGTH), so a single typed
// character simply means "no search yet" instead of an error.
function withValidSearch(filters: ProblemFilters): ProblemFilters {
  const search = filters.search?.trim();
  return { ...filters, search: search && search.length >= 2 ? search : undefined };
}

// DG-PROB-001 FE: the signal is only added when given, so callers that don't abort send the same config as before.
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

export async function getProblemDashboard(filters: ProblemFilters = {}, signal?: AbortSignal): Promise<ProblemDashboardResponse> {
  const { data } = await api.get<ApiResponse<ProblemDashboardResponse>>('/v1/problems', {
    params: withValidSearch(filters),
    ...withSignal(signal),
  });
  return data.payload!;
}

/** Organization-wide counts for the same filters (cached for about a minute on the server). */
export async function getProblemOverview(filters: ProblemFilters = {}, signal?: AbortSignal): Promise<ProblemOverview> {
  // Counts are not paged or sorted, so those parameters are not sent.
  const countFilters: ProblemFilters = { ...filters };
  delete countFilters.page;
  delete countFilters.pageSize;
  delete countFilters.sort;
  const { data } = await api.get<ApiResponse<ProblemOverview>>('/v1/problems/summary', {
    params: withValidSearch(countFilters),
    ...withSignal(signal),
  });
  return data.payload!;
}

export async function getProblemFilterOptions(): Promise<ProblemFilterOptions> {
  const { data } = await api.get<ApiResponse<ProblemFilterOptions>>('/v1/problems/filters');
  return data.payload!;
}

export async function getProblemDetail(source: ProblemSource, findingId: string, signal?: AbortSignal): Promise<ProblemDetail> {
  const url = `/v1/problems/${source}/${findingId}`;
  const { data } = signal
    ? await api.get<ApiResponse<ProblemDetail>>(url, { signal })
    : await api.get<ApiResponse<ProblemDetail>>(url);
  return data.payload!;
}
