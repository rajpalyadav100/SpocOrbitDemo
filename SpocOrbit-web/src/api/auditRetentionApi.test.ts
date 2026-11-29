import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), put: vi.fn() } }));

import { api } from './client';
import { listCleanupHistory, saveRetentionPolicy } from './auditRetentionApi';

const W = 'w1';
const base = `/v1/websites/${W}/audit-retention`;

describe('auditRetentionApi (DG-ON-013-F2)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.put).mockReset();
  });

  it('saves the retention policy with a PUT', async () => {
    vi.mocked(api.put).mockResolvedValueOnce({ data: { payload: { autoCleanupEnabled: true } } });
    const body = { snapshotRetentionDays: 90, pageDataRetentionDays: 60, comparisonRetentionDays: 180, autoCleanupEnabled: true };

    await saveRetentionPolicy(W, body);

    expect(api.put).toHaveBeenCalledWith(base, body);
  });

  it('lists cleanup history with page/pageSize', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 1 } } });

    await listCleanupHistory(W, { pageNumber: 3, pageSize: 10 });

    expect(api.get).toHaveBeenCalledWith(`${base}/cleanup-history`, { params: { page: 3, pageSize: 10 } });
  });
});
