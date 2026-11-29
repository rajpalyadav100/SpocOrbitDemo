import { describe, it, expect } from 'vitest';
import type { AmHistoryItem } from '../../../types/auditMonitoring';
import { percentOf, resultOf, ruleSetNotice, scoreText, toApiSort, validateCompare } from './lib';

const audit = (over: Partial<AmHistoryItem> = {}): AmHistoryItem => ({
  snapshotId: 'a1', auditId: 'j1', websiteId: 'w1', name: 'AUD-1', auditType: 'Manual', auditStatus: 'Completed', startedAt: null, completedAt: null,
  pagesScanned: 10, totalIssues: 5, newIssues: 1, resolvedIssues: 2, persistentIssues: 2, regressedIssues: 0, overallScore: 80, ruleSetVersion: 'v3.2',
  createdAt: '2026-11-01T00:00:00Z', ...over,
});

describe('audit monitoring helpers (DG-ON-013-F1)', () => {
  it('requires both audits, different, and completed', () => {
    expect(validateCompare(undefined, undefined)).toEqual({ previous: 'Select the previous audit.', current: 'Select the current audit.' });
    expect(validateCompare(audit(), audit()).form).toMatch(/different/);
    expect(validateCompare(audit(), audit({ snapshotId: 'a2', auditStatus: 'Running' })).form).toMatch(/completed/);
    expect(validateCompare(audit(), audit({ snapshotId: 'a2' }))).toEqual({});
  });

  it('warns only when both rule-set versions are known and differ', () => {
    expect(ruleSetNotice(audit(), audit({ snapshotId: 'a2' }))).toBeNull();
    expect(ruleSetNotice(audit(), audit({ snapshotId: 'a2', ruleSetVersion: 'v3.3' }))).toMatch(/v3\.2 and v3\.3/);
    expect(ruleSetNotice(audit(), audit({ snapshotId: 'a2', ruleSetVersion: null }))).toBeNull();
  });

  it('shows a missing score as unavailable, not zero, and computes percentages', () => {
    expect(scoreText(null)).toBe('Unavailable');
    expect(scoreText(0)).toBe('0');
    expect(percentOf(14, 128)).toBe('11%');
    expect(percentOf(0, 0)).toBe('0%');
  });

  it('never reports a result for values that are not comparable; scores improve upward, issue counts downward', () => {
    expect(resultOf(4, true, false)).toBe('NotComparable');
    expect(resultOf(null, true, true)).toBe('NotComparable');
    expect(resultOf(4, true, true)).toBe('Improved');
    expect(resultOf(4, false, true)).toBe('Declined');
    expect(resultOf(0, true, true)).toBe('Unchanged');
  });

  it('maps only offered sort fields to the API', () => {
    expect(toApiSort('-score', ['completed', 'score'])).toEqual({ sortBy: 'score', sortDirection: 'desc' });
    expect(toApiSort('bogus', ['completed'])).toEqual({});
  });
});
