import { describe, it, expect, vi } from 'vitest';

vi.mock('../../api/verificationApi', () => ({ newIdempotencyKey: vi.fn() }));

import type { VerificationRun } from '../../types/verification';
import { beforeAfterRows, effectOf, phaseSteps, pollInterval, retryAfterSeconds, supportView, workflowStatusLabel } from './lib';

const run = (patch: Partial<VerificationRun>): VerificationRun => ({
  id: 'r1', source: 'Seo', findingId: 'f1', ruleCode: 'SEO_X', strategy: 'PageRule', ruleVersion: '1', status: 'Completed',
  phase: 'Completed', outcome: 'Passed', reason: null, message: null, attempt: 1, cacheHint: null,
  requestedAt: '2026-11-01T00:00:00Z', startedAt: null, completedAt: null, expiresAt: '2026-11-01T00:03:00Z',
  before: { workflowStatus: 'Open', lastSeenAt: '2026-10-30T00:00:00Z' },
  after: { checkedAt: '2026-11-01T00:00:10Z', statusCode: 200, stillDetected: false }, ...patch,
});

describe('verification lib', () => {
  it('polls every 2 s, then every 5 s after 30 s', () => {
    expect(pollInterval(0)).toBe(2000);
    expect(pollInterval(29_999)).toBe(2000);
    expect(pollInterval(30_000)).toBe(5000);
  });

  it('marks earlier phases done and the current one in progress', () => {
    const states = phaseSteps('RunningRule').map((s) => s.state);
    expect(states).toEqual(['done', 'done', 'current', 'todo', 'todo']);
  });

  it('labels workflow Resolved as Verified fixed and nothing else', () => {
    expect(workflowStatusLabel('Resolved')).toBe('Verified fixed');
    expect(workflowStatusLabel('Open')).toBe('Open');
  });

  it('only a Passed run resolves; a Failed run on a resolved problem reopens', () => {
    expect(effectOf(run({}))).toBe('Resolved');
    expect(effectOf(run({ outcome: 'Failed', before: { workflowStatus: 'Resolved' } }))).toBe('Reopened');
    expect(effectOf(run({ outcome: 'Inconclusive' }))).toBe('None');
  });

  it('marks changed cells and shows "Not checked" when the check could not run', () => {
    const passed = beforeAfterRows(run({}), (s) => s);
    expect(passed.find((r) => r.label === 'Status')).toMatchObject({ before: 'Open', after: 'Verified fixed', changed: true });
    const inconclusive = beforeAfterRows(run({ outcome: 'Inconclusive', after: { stillDetected: null } }), (s) => s);
    expect(inconclusive.find((r) => r.label === 'Problem detected')).toMatchObject({ after: 'Not checked', changed: false });
  });

  it('reads Retry-After and maps the support API to a button state', () => {
    expect(retryAfterSeconds({ response: { headers: { 'retry-after': '42' } } })).toBe(42);
    expect(retryAfterSeconds(new Error('x'))).toBeNull();
    const base = { supported: true, strategy: 'PageRule', ruleVersion: '1', reason: null, pageAllowed: true, pageReason: null, entitlementOk: true, activeRunId: null };
    expect(supportView(base).kind).toBe('ready');
    expect(supportView({ ...base, entitlementOk: false }).kind).toBe('upgrade');
    expect(supportView({ ...base, supported: false, reason: 'Next scan' })).toEqual({ kind: 'blocked', text: 'Next scan' });
    expect(supportView({ ...base, activeRunId: 'r9' })).toEqual({ kind: 'active', runId: 'r9' });
  });
});
