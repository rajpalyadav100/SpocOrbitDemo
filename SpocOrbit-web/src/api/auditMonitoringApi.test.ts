import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn(), patch: vi.fn() } }));

import { api } from './client';
import {
  compareAuditSnapshots, exportAuditHistory, exportAuditSnapshot, getAuditMonitoringOverview, listAuditHistory, listIssueLifecycle, rangeToDates,
  updateIssueReviewStatus,
} from './auditMonitoringApi';

const W = 'w1';
const base = `/v1/websites/${W}`;

describe('auditMonitoringApi (DG-ON-013-F1)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
    vi.mocked(api.patch).mockReset();
  });

  it('turns "last N days" into from/to instants', () => {
    const now = Date.parse('2026-11-10T00:00:00Z');
    expect(rangeToDates(30, now)).toEqual({ from: '2026-10-11T00:00:00.000Z', to: '2026-11-10T00:00:00.000Z' });
    expect(rangeToDates(undefined, now)).toEqual({});
  });

  it('lists audit history with page/pageSize, drops empty filters and unwraps the payload', async () => {
    const payload = { items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 1 };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    const result = await listAuditHistory(W, { pageNumber: 2, pageSize: 10, search: '', status: 'Completed', sortBy: 'score', sortDirection: 'desc' });

    expect(api.get).toHaveBeenCalledWith(`${base}/audit-history`, { params: { page: 2, pageSize: 10, status: 'Completed', sortBy: 'score', sortDirection: 'desc' } });
    expect(result).toEqual(payload);
  });

  it('loads the overview for the period as from/to', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { dataState: 'Available' } } });

    await getAuditMonitoringOverview(W, 30);

    const [url, config] = vi.mocked(api.get).mock.calls[0];
    expect(url).toBe(`${base}/audit-monitoring/overview`);
    expect(config?.params).toEqual({ from: expect.any(String), to: expect.any(String) });
  });

  it('posts the two snapshot ids to the compare endpoint', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { id: 'c1' } } });

    const result = await compareAuditSnapshots(W, { fromSnapshotId: 'a', toSnapshotId: 'b' });

    expect(api.post).toHaveBeenCalledWith(`${base}/audit-history/compare`, { fromSnapshotId: 'a', toSnapshotId: 'b' });
    expect(result).toEqual({ id: 'c1' });
  });

  it('patches only the review status, never the lifecycle classification', async () => {
    vi.mocked(api.patch).mockResolvedValueOnce({ data: { payload: { findingId: 'f1' } } });

    await updateIssueReviewStatus(W, 'f1', 'Accepted');

    expect(api.patch).toHaveBeenCalledWith(`${base}/issues/f1/review-status`, { reviewStatus: 'Accepted' });
  });

  // Design gap 6
  it('sends the lifecycle severity, category, sort and last-seen range (as from/to)', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { items: [], page: 1, pageSize: 25, totalCount: 0, totalPages: 1 } } });

    await listIssueLifecycle(W, { pageNumber: 1, pageSize: 25, severity: 'High', category: 'Links', sortBy: 'severity', sortDirection: 'asc', rangeDays: 7 });

    const [url, config] = vi.mocked(api.get).mock.calls[0];
    expect(url).toBe(`${base}/issues/lifecycle`);
    const params = (config as { params: Record<string, unknown> }).params;
    expect(params).toEqual(expect.objectContaining({ page: 1, pageSize: 25, severity: 'High', category: 'Links', sortBy: 'severity', sortDirection: 'asc' }));
    expect(params.from).toEqual(expect.any(String));
    expect(params).not.toHaveProperty('rangeDays');
  });

  it('downloads the audit history and a snapshot as blobs, named by the server', async () => {
    const blob = new Blob(['a,b']);
    vi.mocked(api.get)
      .mockResolvedValueOnce({ data: blob, headers: { 'content-disposition': 'attachment; filename="audit-history-20261127-1200.csv"' } })
      .mockResolvedValueOnce({ data: blob, headers: {} });

    const history = await exportAuditHistory(W, { status: 'Completed', search: '' });
    expect(vi.mocked(api.get).mock.calls[0]).toEqual([`${base}/audit-history/export`, { params: { status: 'Completed' }, responseType: 'blob' }]);
    expect(history.filename).toBe('audit-history-20261127-1200.csv');

    const snapshot = await exportAuditSnapshot(W, 's1');
    expect(vi.mocked(api.get).mock.calls[1]).toEqual([`${base}/audit-history/s1/export`, { responseType: 'blob' }]);
    expect(snapshot).toEqual({ blob, filename: 'audit-snapshot.csv' });
  });
});
