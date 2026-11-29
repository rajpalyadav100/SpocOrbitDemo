import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn() } }));

import { api } from './client';
import { createOnPageReport, getOnPageReportSection, listOnPageReports } from './onPageReportApi';
import type { OprReportRequest } from '../types/onPageReport';

const base = '/v1/on-page-seo/reports';

describe('onPageReportApi (DG-ON-014-F1)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('creates a report with the Idempotency-Key header and unwraps the payload', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { id: 'r1' } } });
    const body: OprReportRequest = { websiteId: 'w1', auditRunId: 'a1', name: 'Nov report', reportType: 'full', sections: ['summary'], format: 'Pdf' };

    const result = await createOnPageReport(body, 'key-1');

    expect(api.post).toHaveBeenCalledWith(base, body, { headers: { 'Idempotency-Key': 'key-1' } });
    expect(result).toEqual({ id: 'r1' });
  });

  it('lists history with page/pageSize and drops empty filters', async () => {
    const payload = { items: [], page: 2, pageSize: 10, totalCount: 0, totalPages: 1 };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    await listOnPageReports({ pageNumber: 2, pageSize: 10, websiteId: 'w1', status: 'Failed', search: '' });

    expect(api.get).toHaveBeenCalledWith(base, { params: { page: 2, pageSize: 10, websiteId: 'w1', status: 'Failed' } });
  });

  it('loads one section by key (the backend does not page or filter sections)', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { key: 'technicalIssues', status: 'Available', data: [] } } });

    const section = await getOnPageReportSection('r1', 'technicalIssues');

    expect(api.get).toHaveBeenCalledWith(`${base}/r1/sections/technicalIssues`, {});
    expect(section.status).toBe('Available');
  });
});
