import { describe, it, expect, vi, beforeEach } from 'vitest';
import { getPerformancePage, listPerformancePages, runPerformanceAudit } from './performanceApi';

vi.mock('./client', () => ({
  api: { get: vi.fn(), post: vi.fn() },
}));

// Imported after the mock so we get the mocked instance.
import { api } from './client';

describe('performanceApi', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
  });

  it('listPerformancePages drops empty filters, sends the backend parameter names and maps rows (missing metric stays null, not 0)', async () => {
    const item = { pageId: 'p1', pageUrl: 'https://x.test/a', auditId: 'a1', device: 'Mobile', measurementType: 'Lab', source: 'PageSpeed Insights', measuredAt: '2026-11-01T10:00:00Z', isStale: false, score: 88, lcp: 2400, inp: null, cls: 0.05, rating: 'Good' };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: { items: [item], page: 2, pageSize: 10, totalCount: 11, totalPages: 2 } } });

    const result = await listPerformancePages('w1', { auditId: 'a1', search: '', device: 'Mobile', status: 'Good', sort: 'score', direction: 'desc', pageNumber: 2, pageSize: 10 });

    expect(api.get).toHaveBeenCalledWith('/v1/websites/w1/performance/pages', {
      params: { auditId: 'a1', device: 'Mobile', sortBy: 'score', sortDirection: 'desc', rating: 'Good', pageNumber: 2, pageSize: 10 },
    });
    expect(result.totalCount).toBe(11);
    expect(result.items[0].url).toBe('https://x.test/a');
    expect(result.items[0].score.value).toBe(88);
    expect(result.items[0].inp.value).toBeNull();
    expect(result.sources).toContain('PageSpeed Insights');
  });

  it('getPerformancePage maps the backend detail (pageUrl + metrics[]) and never turns a missing metric into 0', async () => {
    const metric = (code: string, name: string, value: number | null, available = value !== null) => ({
      metricCode: code, metricName: name, measurementType: 'Lab', device: 'Mobile', value, unit: null, rating: available ? 'Good' : null,
      source: 'PageSpeed Insights', sourceVersion: null, measuredAt: '2026-11-01T10:00:00Z', isStale: false, available,
    });
    const payload = { pageId: 'p1', pageUrl: 'https://x.test/a', auditId: 'a1', lastMeasuredAt: null, isStale: false, issueCount: 3, recommendationCount: 2,
      metrics: [metric('SCORE', 'Score', 91), metric('LCP', 'LCP', 2100), metric('INP', 'INP', null, false)] };
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload } });

    const d = await getPerformancePage('w1', 'p1', 'a1');

    expect(d.url).toBe('https://x.test/a');
    expect(d.score.value).toBe(91);
    expect(d.inp.value).toBeNull();
    expect(d.cls.value).toBeNull();
    expect(d.trend).toEqual([]);
    expect([d.issueCount, d.recommendationCount]).toEqual([3, 2]);
  });

  it('runPerformanceAudit posts to audits with the Idempotency-Key header', async () => {
    const payload = { id: 'a2', status: 'Queued' };
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload } });

    const result = await runPerformanceAudit('w1', { pageId: 'p1' }, 'key-1');

    expect(api.post).toHaveBeenCalledWith('/v1/websites/w1/performance/audits', { pageId: 'p1' }, { headers: { 'Idempotency-Key': 'key-1' } });
    expect(result).toEqual(payload);
  });
});
