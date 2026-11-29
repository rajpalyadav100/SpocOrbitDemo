import { describe, it, expect, vi, beforeEach } from 'vitest';
import { exportTechnicalSeo, listTechnicalFindings, runRuleEngine, updateTechnicalRule } from './technicalSeoApi';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn() } }));

import { api } from './client';

describe('technicalSeoApi (DG-ON-004)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
    vi.mocked(api.put).mockReset();
  });

  it('listTechnicalFindings uses the audit route, drops empty filters and unwraps the payload', async () => {
    const payload = { items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 1 };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    const result = await listTechnicalFindings('w1', 'a1', { pageNumber: 1, pageSize: 10, search: '', severity: 'Error', sortBy: 'ruleCode', sortDirection: 'asc' });

    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/audits/a1/technical-seo/findings', {
      params: { pageNumber: 1, pageSize: 10, search: undefined, status: undefined, severity: 'Error', category: undefined, sortBy: 'ruleCode', sortDirection: 'asc' },
    });
    expect(result).toEqual(payload);
  });

  it('runRuleEngine sends the Idempotency-Key header', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { auditId: 'a1', status: 'Queued', message: 'ok' } } });
    await runRuleEngine('w1', 'a1', 'key-1');
    expect(api.post).toHaveBeenCalledWith('/v1/websites/w1/audits/a1/technical-seo/evaluations', {}, { headers: { 'Idempotency-Key': 'key-1' } });
  });

  it('exportTechnicalSeo requests the filtered tab as a blob and reads the file name (GAP-05)', async () => {
    const blob = new Blob(['a,b']);
    vi.mocked(api.get).mockResolvedValueOnce({ data: blob, headers: { 'content-disposition': 'attachment; filename="technical-seo-findings.csv"' } });

    const file = await exportTechnicalSeo('w1', 'a1', { scope: 'findings', severity: 'Error', search: '' });

    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/audits/a1/technical-seo/export', {
      params: expect.objectContaining({ scope: 'findings', severity: 'Error', search: undefined, pageNumber: undefined }), responseType: 'blob',
    });
    expect(file).toEqual({ blob, filename: 'technical-seo-findings.csv' });
  });

  it('updateTechnicalRule sends only severity and enabled', async () => {
    vi.mocked(api.put).mockResolvedValueOnce({ data: { payload: { code: 'TECH-001' } } });
    await updateTechnicalRule('w1', 'TECH-001', { severity: 'Warning', enabled: false });
    expect(api.put).toHaveBeenCalledWith('/v1/websites/w1/technical-seo/rules/TECH-001', { severity: 'Warning', enabled: false });
  });
});
