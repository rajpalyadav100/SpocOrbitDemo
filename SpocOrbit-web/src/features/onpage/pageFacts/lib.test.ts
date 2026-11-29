import { describe, expect, it } from 'vitest';
import { auditLabel } from './lib';

// Design gap 2: readable audit numbers in the audit-run selectors.
describe('auditLabel', () => {
  const runs = [
    { jobId: 'b', requestedAt: '2026-11-12T11:00:00Z' },
    { jobId: 'a', requestedAt: '2026-11-12T09:24:00Z' },
  ];

  it("uses the backend's audit number when it is sent", () => {
    expect(auditLabel({ ...runs[0], auditCode: 'AUD-20261112-007' }, runs)).toMatch(/^AUD-20261112-007 \(/);
  });

  it('works the number out from the same-day runs when the backend sends none', () => {
    expect(auditLabel(runs[0], runs)).toMatch(/^AUD-20261112-002 \(/);
    expect(auditLabel(runs[1], runs)).toMatch(/^AUD-20261112-001 \(/);
  });
});
