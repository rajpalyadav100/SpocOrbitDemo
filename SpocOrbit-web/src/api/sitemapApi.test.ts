import { describe, it, expect, vi, beforeEach } from 'vitest';
import { exportSitemaps, getSitemapSummary, listSitemapUrls, runSitemapValidation } from './sitemapApi';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn() } }));

// Imported after the mock so we get the mocked instance.
import { api } from './client';

const W = 'w1';
const A = 'a1';

describe('sitemapApi (FE-ON-008)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('getSitemapSummary reads the audit-scoped summary and unwraps the payload', async () => {
    const payload = { auditId: A, processingStatus: 'Completed' };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    expect(await getSitemapSummary(W, A)).toEqual(payload);
    expect(api.get).toHaveBeenCalledWith(`/v1/websites/${W}/audits/${A}/sitemaps/summary`, {});
  });

  it('listSitemapUrls reads one sitemap, sends paging as `page` plus the active filters, and drops empty ones', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { items: [] } } });

    await listSitemapUrls(W, A, 's1', { pageNumber: 2, pageSize: 25, search: '', status: 'Warning', canonicalStatus: 'Conflict', foundInCrawl: 'false' });

    const [url, config] = vi.mocked(api.get).mock.calls[0];
    expect(url).toBe(`/v1/websites/${W}/audits/${A}/sitemaps/s1/urls`);
    expect(config).toEqual({ params: expect.objectContaining({ page: 2, pageSize: 25, status: 'Warning', canonicalStatus: 'Conflict', foundInCrawl: 'false', search: undefined }) });
  });

  it('runSitemapValidation posts to the audit\'s validate endpoint', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { status: 'Pending', alreadyInProgress: false } } });

    const result = await runSitemapValidation(W, A);

    expect(result).toEqual({ status: 'Pending', alreadyInProgress: false });
    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${W}/audits/${A}/sitemaps/validate`, {});
  });

  it('exportSitemaps requests the filtered scope of one file as a blob and reads the file name (GAP-06)', async () => {
    const blob = new Blob(['a,b']);
    vi.mocked(api.get).mockResolvedValueOnce({ data: blob, headers: { 'content-disposition': 'attachment; filename="sitemap-urls.csv"' } });

    const file = await exportSitemaps(W, A, { scope: 'urls', sitemapId: 's1', canonicalStatus: 'Conflict', search: '' });

    expect(api.get).toHaveBeenCalledWith(`/v1/websites/${W}/audits/${A}/sitemaps/export`, {
      params: expect.objectContaining({ scope: 'urls', sitemapId: 's1', canonicalStatus: 'Conflict', search: undefined, page: undefined }), responseType: 'blob',
    });
    expect(file).toEqual({ blob, filename: 'sitemap-urls.csv' });
  });
});
