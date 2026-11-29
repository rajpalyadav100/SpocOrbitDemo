import { describe, it, expect } from 'vitest';
import type { PerfSchedule, PerfSettings } from '../../../types/performance';
import { metricValueText, validateSchedule, validateSettings } from './lib';

describe('performance lib (FE-ON-012)', () => {
  it('shows a missing metric as Unavailable, never as zero', () => {
    expect(metricValueText({ value: null, unit: 's' })).toBe('Unavailable');
    expect(metricValueText({ value: 0, unit: 's' })).toBe('0 s');
    expect(metricValueText({ value: 2.1, unit: 's' })).toBe('2.1 s');
  });

  it('rejects settings outside the plan limits the server returned', () => {
    const s = { crawlLimitPerRun: 2000, crawlLimitMax: 1000, retentionDays: 120, retentionMaxDays: 90, defaultFrequency: 'Daily', allowedFrequencies: ['Manual', 'Weekly'] } as PerfSettings;
    const e = validateSettings(s);
    expect(e.crawlLimitPerRun).toContain('1000');
    expect(e.retentionDays).toContain('90');
    expect(e.defaultFrequency).toBeDefined();
    expect(validateSettings({ ...s, crawlLimitPerRun: 500, retentionDays: 30, defaultFrequency: 'Weekly' })).toEqual({});
  });

  it('requires valid recipients and a permitted frequency only when the schedule is enabled', () => {
    const base = { enabled: true, frequency: 'Daily', allowedFrequencies: ['Weekly'], time: '09:00', timezone: 'UTC', recipients: ['not-an-email'], maxRecipients: null, pageScope: 'All', pageId: null } as PerfSchedule;
    const e = validateSchedule(base);
    expect(e.frequency).toBeDefined();
    expect(e.recipients).toBeDefined();
    expect(validateSchedule({ ...base, enabled: false })).toEqual({});
  });
});
