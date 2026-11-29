import { describe, it, expect, vi, beforeEach } from 'vitest';
import { getContentSummary, listContentIssues, updateContentIssueStatus } from './contentQualityApi';

vi.mock('./client', () => ({ api: { get: vi.fn(), put: vi.fn() } }));

// Imported after the mock so we get the mocked instance.
import { api } from './client';

const W = 'w1';
const A = 'a1';

describe('contentQualityApi (DG-ON-006)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.put).mockReset();
  });

  it('getContentSummary reads the audit-scoped summary and unwraps the payload', async () => {
    const payload = { auditId: A, status: 'Completed' };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    expect(await getContentSummary(W, A)).toEqual(payload);
    expect(api.get).toHaveBeenCalledWith(`/v1/websites/${W}/audits/${A}/content-quality/summary`, {});
  });

  it('listContentIssues sends the active filters and sort, and drops empty ones', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { items: [] } } });

    await listContentIssues(W, A, { pageNumber: 2, pageSize: 25, search: '', severity: 'Warning', sortBy: 'ruleCode', sortDirection: 'desc' });

    const [url, config] = vi.mocked(api.get).mock.calls[0];
    expect(url).toBe(`/v1/websites/${W}/audits/${A}/content-quality/issues`);
    expect((config as { params: Record<string, unknown> }).params).toMatchObject({
      pageNumber: 2, pageSize: 25, severity: 'Warning', sortBy: 'ruleCode', sortDirection: 'desc', search: undefined,
    });
  });

  it('updateContentIssueStatus sends only the status', async () => {
    vi.mocked(api.put).mockResolvedValueOnce({ data: { payload: { issueId: 'i1', status: 'Ignored', findingsUpdated: 3 } } });

    const result = await updateContentIssueStatus(W, A, 'i1', { status: 'Ignored' });

    expect(api.put).toHaveBeenCalledWith(`/v1/websites/${W}/audits/${A}/content-quality/issues/i1/status`, { status: 'Ignored' });
    expect(result).toEqual({ issueId: 'i1', status: 'Ignored', findingsUpdated: 3 });
  });
});
