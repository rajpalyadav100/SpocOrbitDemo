import { describe, it, expect, vi, beforeEach } from 'vitest';

vi.mock('./client', () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), patch: vi.fn() } }));

import { api } from './client';
import { createFixPlan, createPageComparison, listPageComparisons, listPageImprovementHistory, reauditPerformancePage, updateFixPlanItemStatus } from './performanceFixApi';

const WID = 'w1';

describe('performanceFixApi (FE-ON-012-F2)', () => {
  beforeEach(() => {
    vi.mocked(api.get).mockReset();
    vi.mocked(api.post).mockReset();
    vi.mocked(api.patch).mockReset();
  });

  it('creates a fix plan with an Idempotency-Key and unwraps the payload', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { id: 'plan1' } } });
    const body = { name: 'Plan', pageId: 'p1', baselineAuditId: 'a1', targetScore: 90, description: null, recommendationIds: ['r1'] };

    const result = await createFixPlan(WID, body, 'key-1');

    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${WID}/performance/fix-plans`, body, { headers: { 'Idempotency-Key': 'key-1' } });
    expect(result).toEqual({ id: 'plan1' });
  });

  it('sends the item ETag as a quoted If-Match on a status change', async () => {
    vi.mocked(api.patch).mockResolvedValueOnce({ data: { payload: { id: 'i1' } } });

    await updateFixPlanItemStatus(WID, 'plan1', 'i1', { status: 'Completed', notes: 'done' }, 'etag-1');

    expect(api.patch).toHaveBeenCalledWith(`/v1/websites/${WID}/performance/fix-plans/plan1/items/i1/status`, { status: 'Completed', notes: 'done' }, { headers: { 'If-Match': '"etag-1"' } });
  });

  it('re-audits one page through the backend reaudit route, sending only the fix plan', async () => {
    vi.mocked(api.post).mockResolvedValueOnce({ data: { payload: { id: 'audit2' } } });

    await reauditPerformancePage(WID, 'p1', { baselineAuditId: 'a1', planId: 'plan1', device: 'Mobile' }, 'key-2');

    expect(api.post).toHaveBeenCalledWith(`/v1/websites/${WID}/performance/pages/p1/reaudit`, { fixPlanId: 'plan1' }, { headers: { 'Idempotency-Key': 'key-2' } });
  });

  it('maps the improvement timeline list to a filtered, paged result', async () => {
    const ev = (type: string, at: string, extra: object = {}) => ({ id: null, type, at, title: type, detail: null, auditId: null, planId: null, itemId: null, outcome: null, ...extra });
    vi.mocked(api.get).mockResolvedValue({ data: { payload: [
      ev('InitialAudit', '2026-11-01T10:00:00Z'), ev('IssuesDetected', '2026-11-01T10:01:00Z'),
      ev('Comparison', '2026-11-05T10:00:00Z', { outcome: 'Improved' }), ev('Comparison', '2026-11-06T10:00:00Z', { outcome: 'Regressed' }),
    ] } });

    const all = await listPageImprovementHistory(WID, 'p1', { pageNumber: 1, pageSize: 3 });
    expect(all.totalCount).toBe(4);
    expect(all.items).toHaveLength(3);
    expect(all.totalPages).toBe(2);
    expect(all.statuses).toEqual(['Improved', 'Regressed']);
    expect(all.items[2].type).toBe('Improvement');

    const only = await listPageImprovementHistory(WID, 'p1', { eventType: 'Regression', pageNumber: 1, pageSize: 10 });
    expect(only.items.map((e) => e.type)).toEqual(['Regression']);
    expect(api.get).toHaveBeenCalledWith(`/v1/websites/${WID}/performance/pages/p1/improvement-history`, {});
  });

  it('maps the backend comparison list: one comparison per device and Lab/Field type, filtered by baseline, values untouched', async () => {
    const item = (device: string, type: string, code: string, b: number | null, u: number | null) => ({
      id: `${device}${type}${code}`, metricCode: code, metricName: code, measurementType: type, device, baselineValue: b, updatedValue: u, unit: null, difference: null,
      improvementPercent: null, outcome: 'Improved', unavailableReason: b === null ? 'No baseline value' : null, baselineMeasurementType: type, updatedMeasurementType: type,
      baselineProvider: 'PageSpeed Insights', updatedProvider: 'PageSpeed Insights', baselineMeasuredAt: '2026-11-01T10:00:00Z', updatedMeasuredAt: '2026-11-05T10:00:00Z',
    });
    const cmp = (baselineAuditId: string) => ({ pageId: 'p1', pageUrl: 'https://x.test/a', baselineAuditId, reauditId: 'r1', fixPlanId: null, comparedAt: '2026-11-05T10:00:00Z',
      improved: 1, regressed: 0, unchanged: 0, unavailable: 1, unavailableReason: null,
      items: [item('Desktop', 'Lab', 'SCORE', 50, 60), item('Mobile', 'Lab', 'SCORE', 40, 55), item('Mobile', 'Field', 'LCP', null, null)] });
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: [cmp('a1'), cmp('a0')] } });

    const set = await listPageComparisons(WID, 'p1', { baselineAuditId: 'a1', planId: undefined });

    expect(api.get).toHaveBeenCalledWith(`/v1/websites/${WID}/performance/pages/p1/comparisons`, {});
    expect(set.items.map((c) => [c.baseline.device, c.baseline.measurementType, c.compatible])).toEqual([['Mobile', 'Lab', true], ['Mobile', 'Field', false], ['Desktop', 'Lab', true]]);
    expect(set.items[0].rows).toEqual([{ metric: 'Score', unit: null, before: 40, after: 55 }]);
    expect(set.items[1].incompatibleReason).toBe('No baseline value');
    expect(set.items[0].trends.Score).toEqual([]);
  });

  it('createPageComparison needs a re-audit and says so when there is none', async () => {
    vi.mocked(api.get).mockResolvedValueOnce({ data: { payload: [{ id: null, type: 'InitialAudit', at: '2026-11-01T10:00:00Z', title: 't', detail: null, auditId: 'a1', planId: null, itemId: null, outcome: null }] } });

    await expect(createPageComparison(WID, 'p1', {}, 'k')).rejects.toThrow('Run a re-audit of this page first');
    expect(api.post).not.toHaveBeenCalled();
  });
});
