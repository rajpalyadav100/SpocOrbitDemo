import { describe, expect, it } from 'vitest';
import { formatMaintenanceDuration, formatMaintenanceWindow, isAllowedDuringMaintenance } from './maintenanceContent';

// 10:00 PM – 11:30 PM IST on 23 Nov 2026.
const info = { active: true, startsAtUtc: '2026-11-23T16:30:00Z', endsAtUtc: '2026-11-23T18:00:00Z', timeZone: 'Asia/Kolkata' };
const sameDayIst = new Date('2026-11-23T06:00:00Z');

// FE-MNT-001
describe('maintenance schedule formatting', () => {
  it('formats the window in the configured time zone', () => {
    expect(formatMaintenanceWindow(info, sameDayIst)).toBe('Today, 10:00 PM – 11:30 PM (IST)');
  });

  it('formats the duration from the window', () => {
    expect(formatMaintenanceDuration(info)).toBe('~ 1 hour 30 minutes');
  });

  it('returns null when timing is missing or invalid', () => {
    expect(formatMaintenanceWindow(null)).toBeNull();
    expect(formatMaintenanceWindow({ active: true, startsAtUtc: info.startsAtUtc })).toBeNull();
    expect(formatMaintenanceDuration({ active: true, startsAtUtc: 'not a date', endsAtUtc: info.endsAtUtc })).toBeNull();
  });
});

describe('isAllowedDuringMaintenance', () => {
  it.each([
    ['/maintenance', true],
    ['/privacy-policy', true],
    ['/terms', true],
    ['/help/articles/x', true],
    ['/dashboard', false],
    ['/login', false],
    ['/register', false],
  ])('%s → %s', (path, allowed) => {
    expect(isAllowedDuringMaintenance(path)).toBe(allowed);
  });
});
