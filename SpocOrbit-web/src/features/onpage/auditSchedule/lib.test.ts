import { describe, it, expect } from 'vitest';
import type { ArPolicy } from '../../../types/auditRetention';
import { retentionDraft, retentionNeedsConfirm, toRetentionRequest, validateRetention } from './lib';

const policy: ArPolicy = {
  id: null, websiteId: null, source: 'PlanDefault', snapshotRetentionDays: 90, pageDataRetentionDays: 30, comparisonRetentionDays: 90, autoCleanupEnabled: false,
  planMaxDays: 365, minSnapshotDays: 30, minPageDataDays: 7, minComparisonDays: 30, updatedAt: null, updatedBy: null,
};

describe('audit schedule helpers (DG-ON-013-F2)', () => {
  it('checks retention periods against the backend minimums and the plan maximum, and page data against snapshots', () => {
    const ok = retentionDraft(policy);
    expect(validateRetention(ok, policy)).toEqual({});
    expect(validateRetention({ ...ok, snapshotRetentionDays: '10' }, policy).snapshotRetentionDays).toMatch(/between 30 and 365/);
    expect(validateRetention({ ...ok, comparisonRetentionDays: '999' }, policy).comparisonRetentionDays).toMatch(/between 30 and 365/);
    expect(validateRetention({ ...ok, pageDataRetentionDays: '120' }, policy).pageDataRetentionDays).toMatch(/longer than the audit snapshots/);
  });

  it('asks for confirmation only when a retention period gets shorter or cleanup is switched on', () => {
    const same = toRetentionRequest(retentionDraft(policy));
    expect(retentionNeedsConfirm(policy, same)).toBe(false);
    expect(retentionNeedsConfirm(policy, { ...same, snapshotRetentionDays: 365 })).toBe(false);
    expect(retentionNeedsConfirm(policy, { ...same, pageDataRetentionDays: 14 })).toBe(true);
    expect(retentionNeedsConfirm(policy, { ...same, autoCleanupEnabled: true })).toBe(true);
  });
});
