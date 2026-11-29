import { api } from './client';
import { rangeToDates } from './dateRange';
import type { ApiResponse, PagedResult } from '../types';
import type {
  AmCompareRequest, AmComparison, AmComparisonListItem, AmExportResult, AmHistoryItem, AmHistoryParams, AmLifecycleEvent, AmLifecycleItem, AmLifecycleParams,
  AmListParams, AmOverview, AmPagedParams, AmReviewStatus, AmSnapshotDetail, AmSnapshotIssue, AmSnapshotPage, AmSnapshotRecommendation,
} from '../types/auditMonitoring';

// DG-ON-013-F1: audit monitoring, audit history, comparison and issue lifecycle (BE-ON-013-F1: AuditHistoryController, IssueLifecycleController).
// The list endpoints take `page`/`pageSize`; the screens work with `pageNumber`, which is mapped here.
const base = (websiteId: string) => `/v1/websites/${websiteId}`;

/** Added only when given, so callers that do not cancel pass no config key. */
const withSignal = (signal?: AbortSignal) => (signal ? { signal } : {});

export { rangeToDates };

/** Empty values are dropped so they are not sent as `search=`; `pageNumber` becomes `page`. */
const paging = <T extends { pageNumber: number; pageSize: number }>(p: T): Record<string, unknown> => {
  const { pageNumber, pageSize, ...rest } = p;
  return { page: pageNumber, pageSize, ...rest };
};
const clean = (o: Record<string, unknown>): Record<string, unknown> =>
  Object.fromEntries(Object.entries(o).filter(([, v]) => v !== '' && v !== undefined && v !== null));

export async function getAuditMonitoringOverview(websiteId: string, periodDays: number, signal?: AbortSignal): Promise<AmOverview> {
  const { data } = await api.get<ApiResponse<AmOverview>>(`${base(websiteId)}/audit-monitoring/overview`, { params: rangeToDates(periodDays), ...withSignal(signal) });
  return data.payload!;
}

export async function listAuditHistory(websiteId: string, p: AmHistoryParams, signal?: AbortSignal): Promise<PagedResult<AmHistoryItem>> {
  const { rangeDays, ...rest } = p;
  const { data } = await api.get<ApiResponse<PagedResult<AmHistoryItem>>>(`${base(websiteId)}/audit-history`, {
    params: clean({ ...paging(rest), ...rangeToDates(rangeDays) }), ...withSignal(signal),
  });
  return data.payload!;
}

/** Design gap 6: file name from Content-Disposition, else the fallback. */
const fileNameOf = (headers: Record<string, unknown> | undefined, fallback: string): string => {
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(String(headers?.['content-disposition'] ?? ''))?.[1];
  return name ? decodeURIComponent(name) : fallback;
};

/** Design gap 6: the whole filtered audit history (not the visible page) as a backend-generated CSV. */
export async function exportAuditHistory(websiteId: string, p: Omit<AmHistoryParams, 'pageNumber' | 'pageSize'>): Promise<AmExportResult> {
  const { rangeDays, ...rest } = p;
  const res = await api.get<Blob>(`${base(websiteId)}/audit-history/export`, { params: clean({ ...rest, ...rangeToDates(rangeDays) }), responseType: 'blob' });
  return { blob: res.data, filename: fileNameOf(res.headers as Record<string, unknown>, 'audit-history.csv') };
}

/** Design gap 6: download of one snapshot (its stored issues as CSV). */
export async function exportAuditSnapshot(websiteId: string, snapshotId: string): Promise<AmExportResult> {
  const res = await api.get<Blob>(`${base(websiteId)}/audit-history/${snapshotId}/export`, { responseType: 'blob' });
  return { blob: res.data, filename: fileNameOf(res.headers as Record<string, unknown>, 'audit-snapshot.csv') };
}

export async function getAuditSnapshot(websiteId: string, snapshotId: string, signal?: AbortSignal): Promise<AmSnapshotDetail> {
  const { data } = await api.get<ApiResponse<AmSnapshotDetail>>(`${base(websiteId)}/audit-history/${snapshotId}`, withSignal(signal));
  return data.payload!;
}

export async function listSnapshotIssues(websiteId: string, snapshotId: string, p: AmListParams, signal?: AbortSignal): Promise<PagedResult<AmSnapshotIssue>> {
  const { data } = await api.get<ApiResponse<PagedResult<AmSnapshotIssue>>>(`${base(websiteId)}/audit-history/${snapshotId}/issues`, { params: clean(paging(p)), ...withSignal(signal) });
  return data.payload!;
}

export async function listSnapshotPages(websiteId: string, snapshotId: string, p: AmListParams, signal?: AbortSignal): Promise<PagedResult<AmSnapshotPage>> {
  const { data } = await api.get<ApiResponse<PagedResult<AmSnapshotPage>>>(`${base(websiteId)}/audit-history/${snapshotId}/pages`, { params: clean(paging(p)), ...withSignal(signal) });
  return data.payload!;
}

export async function listSnapshotRecommendations(websiteId: string, snapshotId: string, p: AmPagedParams, signal?: AbortSignal): Promise<PagedResult<AmSnapshotRecommendation>> {
  const { data } = await api.get<ApiResponse<PagedResult<AmSnapshotRecommendation>>>(`${base(websiteId)}/audit-history/${snapshotId}/recommendations`, { params: paging(p), ...withSignal(signal) });
  return data.payload!;
}

/// Compares two snapshots of the website. The backend stores the pair once, so a repeat request returns the same comparison.
export async function compareAuditSnapshots(websiteId: string, request: AmCompareRequest): Promise<AmComparison> {
  const { data } = await api.post<ApiResponse<AmComparison>>(`${base(websiteId)}/audit-history/compare`, request);
  return data.payload!;
}

export async function listAuditComparisons(websiteId: string, p: AmPagedParams, signal?: AbortSignal): Promise<PagedResult<AmComparisonListItem>> {
  const { data } = await api.get<ApiResponse<PagedResult<AmComparisonListItem>>>(`${base(websiteId)}/audit-history/comparisons`, { params: paging(p), ...withSignal(signal) });
  return data.payload!;
}

export async function getAuditComparison(websiteId: string, comparisonId: string, classification?: string, signal?: AbortSignal): Promise<AmComparison> {
  const { data } = await api.get<ApiResponse<AmComparison>>(`${base(websiteId)}/audit-history/comparisons/${comparisonId}`, {
    params: classification ? { classification } : {}, ...withSignal(signal),
  });
  return data.payload!;
}

export async function listIssueLifecycle(websiteId: string, p: AmLifecycleParams, signal?: AbortSignal): Promise<PagedResult<AmLifecycleItem>> {
  // Design gap 6: the last-detected range is sent as from/to, like the audit history list.
  const { rangeDays, ...rest } = p;
  const { data } = await api.get<ApiResponse<PagedResult<AmLifecycleItem>>>(`${base(websiteId)}/issues/lifecycle`, {
    params: clean({ ...paging(rest), ...rangeToDates(rangeDays) }), ...withSignal(signal),
  });
  return data.payload!;
}

export async function getIssueHistory(websiteId: string, findingId: string, signal?: AbortSignal): Promise<AmLifecycleEvent[]> {
  const { data } = await api.get<ApiResponse<AmLifecycleEvent[]>>(`${base(websiteId)}/issues/${findingId}/history`, withSignal(signal));
  return data.payload!;
}

/// Changes only the user review status; the automatic lifecycle classification is never sent.
export async function updateIssueReviewStatus(websiteId: string, findingId: string, reviewStatus: AmReviewStatus): Promise<AmLifecycleItem> {
  const { data } = await api.patch<ApiResponse<AmLifecycleItem>>(`${base(websiteId)}/issues/${findingId}/review-status`, { reviewStatus });
  return data.payload!;
}
