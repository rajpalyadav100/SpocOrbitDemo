import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn() } }));

import { api } from './client';
import { listAuditSchedules } from './auditScheduleApi';

const W = 'w1';
const base = `/v1/websites/${W}/audit-schedules`;

describe('auditScheduleApi (DG-ON-013-F2)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
  });

  it('lists schedules with page/pageSize and the status filter, and unwraps the payload', async () => {
    const payload = { items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 1 };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    const result = await listAuditSchedules(W, { pageNumber: 2, pageSize: 10, status: 'Active' });

    expect(api.get).toHaveBeenCalledWith(base, { params: { page: 2, pageSize: 10, status: 'Active' } });
    expect(result).toEqual(payload);
  });
});
