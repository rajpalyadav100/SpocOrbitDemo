import { describe, it, expect } from 'vitest';
import type { PerfComparison } from '../../../../types/performanceFix';
import { compareRow, incompatibleReason, tokenizeCode, validateCreatePlan } from './lib';

const side = (over: Partial<PerfComparison['baseline']> = {}): PerfComparison['baseline'] => ({
  auditId: 'a1', at: '2026-11-10T09:00:00Z', device: 'Mobile', source: 'PageSpeed', measurementType: 'Lab', ...over,
});
const comparison = (baseline = side(), current = side({ auditId: 'a2' })): PerfComparison => ({
  id: 'c1', pageId: 'p1', pageUrl: 'https://demo.spocorbit.com/pricing', planId: null, baseline, current, compatible: true, incompatibleReason: null, rows: [],
  trends: { Score: [], LCP: [], INP: [], CLS: [] },
});

describe('fix plan helpers (FE-ON-012-F2)', () => {
  it('scores a lower LCP as improved and a higher one as regressed; the score goes the other way', () => {
    expect(compareRow({ metric: 'LCP', unit: 's', before: 3.2, after: 2.1 })).toMatchObject({ result: 'Improved', differenceText: '−1.1 s' });
    expect(compareRow({ metric: 'LCP', unit: 's', before: 2.1, after: 3.2 }).result).toBe('Regressed');
    expect(compareRow({ metric: 'Score', unit: null, before: 68, after: 88 })).toMatchObject({ result: 'Improved', differenceText: '+20', percentText: '+29.4%' });
    expect(compareRow({ metric: 'CLS', unit: null, before: 0.1, after: 0.1 }).result).toBe('Unchanged');
  });

  it('gives no difference, result or percentage when a value is missing or the baseline is 0', () => {
    expect(compareRow({ metric: 'INP', unit: 'ms', before: null, after: 98 })).toEqual({ difference: null, result: null, differenceText: 'Unavailable', percentText: null });
    expect(compareRow({ metric: 'CLS', unit: null, before: 0, after: 0.05 }).percentText).toBeNull();
  });

  it('refuses to compare Lab with Field, different devices, or different providers', () => {
    expect(incompatibleReason(comparison(), 'p1')).toBeNull();
    expect(incompatibleReason(comparison(side(), side({ measurementType: 'Field' })), 'p1')).toMatch(/Lab measurement cannot be compared with a Field/);
    expect(incompatibleReason(comparison(side(), side({ device: 'Desktop' })), 'p1')).toMatch(/Mobile.*Desktop/);
    expect(incompatibleReason(comparison(side(), side({ source: 'Lighthouse' })), 'p1')).toMatch(/PageSpeed.*Lighthouse/);
    expect(incompatibleReason(comparison(), 'other-page')).toMatch(/different page/);
  });

  it('requires a name, a baseline audit and at least one recommendation, and a 0-100 target', () => {
    const errors = validateCreatePlan({ name: ' ', baselineAuditId: '', targetScore: '150', description: '', recommendationIds: [] });
    expect(Object.keys(errors).sort()).toEqual(['baselineAuditId', 'name', 'recommendations', 'targetScore']);
    expect(validateCreatePlan({ name: 'Plan', baselineAuditId: 'a1', targetScore: '', description: '', recommendationIds: ['r1'] })).toEqual({});
  });

  it('tokenizes code without changing its text', () => {
    const code = '<img src="hero.webp" loading="lazy"> // note\nconst a = 1;';
    expect(tokenizeCode(code).map((t) => t.text).join('')).toBe(code);
    expect(tokenizeCode(code).some((t) => t.kind === 'string')).toBe(true);
  });
});
