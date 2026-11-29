import { describe, it, expect, vi, beforeEach } from 'vitest';
import { exportLinksImages, getLinksImagesSummary, listLinksImagesIssues, updateLinksImagesIssueStatus } from './linksImagesApi';

vi.mock('./client', () => ({ api: { get: vi.fn(), patch: vi.fn() } }));

// Imported after the mock so we get the mocked instance.
import { api } from './client';

const W = 'w1';
const A = 'a1';

describe('linksImagesApi (DG-ON-007)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.patch).mockReset();
  });

  it('getLinksImagesSummary reads the audit-scoped summary and unwraps the payload', async () => {
    const payload = { auditId: A, status: 'Completed' };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    expect(await getLinksImagesSummary(W, A)).toEqual(payload);
    expect(api.get).toHaveBeenCalledWith(`/v1/websites/${W}/audits/${A}/links-images/summary`, {});
  });

  it('listLinksImagesIssues sends paging as `page` plus the active filters, and drops empty ones', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { items: [] } } });

    await listLinksImagesIssues(W, A, { pageNumber: 2, pageSize: 25, search: '', severity: 'Warning', type: 'Image' });

    const [url, config] = vi.mocked(api.get).mock.calls[0];
    expect(url).toBe(`/v1/websites/${W}/audits/${A}/links-images/issues`);
    expect(config).toEqual({ params: expect.objectContaining({ page: 2, pageSize: 25, severity: 'Warning', type: 'Image', search: undefined }) });
  });

  it('updateLinksImagesIssueStatus PATCHes Open or Ignored', async () => {
    vi.mocked(api.patch).mockResolvedValueOnce({ data: { payload: { issueId: 'i1', ruleCode: 'LINK-001', status: 'Ignored', findingsUpdated: 3 } } });

    await updateLinksImagesIssueStatus(W, A, 'i1', { status: 'Ignored' });

    expect(api.patch).toHaveBeenCalledWith(`/v1/websites/${W}/audits/${A}/links-images/issues/i1/status`, { status: 'Ignored' });
  });

  it('exportLinksImages takes the filename from Content-Disposition and rejects when the export fails', async () => {
    const blob = new Blob(['a']);
    vi.mocked(api.get).mockResolvedValueOnce({ data: blob, headers: { 'content-disposition': 'attachment; filename="links-issues.csv"' } });

    expect(await exportLinksImages(W, A, { scope: 'issues', type: 'Link' })).toEqual({ blob, filename: 'links-issues.csv' });
    expect(vi.mocked(api.get).mock.calls[0][1]).toEqual(expect.objectContaining({ responseType: 'blob', params: expect.objectContaining({ scope: 'issues', type: 'Link' }) }));

    vi.mocked(api.get).mockRejectedValueOnce(new Error('export failed'));
    await expect(exportLinksImages(W, A, { scope: 'images' })).rejects.toThrow('export failed');
  });
});
