import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn() } }));

import { api } from './client';
import { getExtractionSummary, listPageFactElements, listPageFacts, startExtraction } from './pageFactsApi';

describe('pageFactsApi (DG-ON-003)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('startExtraction posts retryFailedOnly with the Idempotency-Key header', async () => {
    vi.mocked(api.post).mockResolvedValue({ data: { payload: { auditId: 'a1', status: 'Queued' } } });
    await expect(startExtraction('w1', 'a1', 'key-1')).resolves.toEqual({ auditId: 'a1', status: 'Queued' });
    expect(api.post).toHaveBeenCalledWith('/v1/websites/w1/audits/a1/extractions', { retryFailedOnly: false }, { headers: { 'Idempotency-Key': 'key-1' } });
  });

  it('getExtractionSummary unwraps the payload', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: { auditId: 'a1' } } });
    await expect(getExtractionSummary('w1', 'a1')).resolves.toEqual({ auditId: 'a1' });
    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/audits/a1/extractions/summary');
  });

  it('listPageFacts sends pageNumber, filters and sort, and omits an empty search', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: { items: [] } } });
    await listPageFacts('w1', 'a1', { pageNumber: 2, pageSize: 10, search: '', status: 'Failed', sortBy: 'wordCount', sortDirection: 'desc' });
    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/audits/a1/page-facts', {
      params: { pageNumber: 2, pageSize: 10, search: undefined, status: 'Failed', type: undefined, issues: undefined, sortBy: 'wordCount', sortDirection: 'desc' },
    });
  });

  it('listPageFactElements selects the element type on the shared endpoint', async () => {
    vi.mocked(api.get).mockResolvedValue({ data: { payload: { items: [] } } });
    await listPageFactElements('w1', 'a1', 'headings', { pageNumber: 1, pageSize: 10, search: 'seo' });
    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/audits/a1/page-facts/elements', {
      params: { type: 'headings', pageNumber: 1, pageSize: 10, search: 'seo' },
    });
  });
});
