import { describe, it, expect, vi, beforeEach } from 'vitest';
import { bulkRecommendationAction, listRecommendations, restoreRecommendationVersion } from './recommendationsApi';

vi.mock('./client', () => ({
  api: { get: vi.fn(), post: vi.fn(), put: vi.fn() },
}));

// Imported after the mock so we get the mocked instance.
import { api } from './client';

const W = 'w-1';

describe('recommendationsApi (FE-ON-011)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('listRecommendations sends the filters as query params, drops empty ones and unwraps the payload', async () => {
    const payload = { items: [], page: 2, pageSize: 10, totalCount: 0, totalPages: 0 };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    const result = await listRecommendations(W, { pageNumber: 2, pageSize: 10, status: 'Pending', search: '', tag: 'homepage' });

    expect(api.get).toHaveBeenCalledWith(`/v1/websites/${W}/recommendations`, { params: { pageNumber: 2, pageSize: 10, status: 'Pending', tag: 'homepage' } });
    expect(result).toEqual(payload);
  });

  it('bulkRecommendationAction posts to bulk-actions with the idempotency key and returns the per-record results', async () => {
    const payload = { results: [{ id: 'a', success: true, error: null }, { id: 'b', success: false, error: 'Not allowed' }] };
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload } });

    const result = await bulkRecommendationAction(W, { ids: ['a', 'b'], action: 'approve' }, 'key-1');

    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${W}/recommendations/bulk-actions`, { ids: ['a', 'b'], action: 'approve' }, { headers: { 'Idempotency-Key': 'key-1' } });
    expect(result.results[1]).toEqual({ id: 'b', success: false, error: 'Not allowed' });
  });

  it('restoreRecommendationVersion posts to the restore route of that version', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { id: 'r1' } } });

    await restoreRecommendationVersion(W, 'r1', 'v2', 'key-2');

    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${W}/recommendations/r1/versions/v2/restore`, {}, { headers: { 'Idempotency-Key': 'key-2' } });
  });
});
