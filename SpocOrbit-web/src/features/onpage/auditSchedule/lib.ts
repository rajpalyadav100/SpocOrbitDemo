import { toErrorMessage } from '../../../api/client';
import type { UserRole } from '../../../types/common';
import type { ArPolicy, ArSaveRequest } from '../../../types/auditRetention';
import type { AsFrequency } from '../../../types/auditSchedule';
import { httpStatusOf } from '../../verification/lib';
import { AUDIT_NOTIFICATIONS_PATH, AUDIT_RETENTION_PATH, AUDIT_SCHEDULES_PATH, ONPAGE_SETTINGS_PATH } from '../lib';

// DG-ON-013-F2: pure helpers for audit schedules, notifications and retention (rules copied from the backend's AuditScheduleRules / AuditRetentionRules).

export const SCHEDULE_STATUSES = ['Active', 'Disabled'] as const;
export const DAYS_OF_WEEK = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
export const DELIVERY_STATUSES = ['Pending', 'Sent', 'Failed'] as const;
export const statusLabel = (s: string): string => s.replace(/([a-z])([A-Z])/g, '$1 $2');

/** Glyph + text, so a status is never colour alone. */
export const STATUS_GLYPH: Record<string, string> = {
  Completed: '✓', Success: '✓', Sent: '✓', Active: '✓', Enabled: '✓', Failed: '✕', Running: '…', Pending: '…', Skipped: '−', Disabled: '⏸', Cancelled: '−',
};

/** Only organization owners and admins may use the administrative screens (notification history, retention, cleanup). */
export const isAdminRole = (roles: ReadonlyArray<UserRole> | undefined): boolean => !!roles?.some((r) => r === 'Owner' || r === 'Admin');

// ---- Paths (website and schedule context travel in every link) ----

const qs = (o: Record<string, string | undefined>): string => {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(o)) if (v) p.set(k, v);
  const s = p.toString();
  return s ? `?${s}` : '';
};
export const schedulesPath = (websiteId?: string) => `${AUDIT_SCHEDULES_PATH}${qs({ websiteId })}`;
/** GAP-09: create, edit, enable and disable a schedule on the On-Page SEO Settings page (the single scheduling UI). */
export const scheduleSettingsPath = (websiteId?: string) => `${ONPAGE_SETTINGS_PATH}${qs({ websiteId })}`;
export const scheduleDetailPath = (id: string, websiteId: string) => `${AUDIT_SCHEDULES_PATH}/${id}${qs({ websiteId })}`;
export const notificationsPath = (websiteId?: string) => `${AUDIT_NOTIFICATIONS_PATH}${qs({ websiteId })}`;
export const notificationHistoryPath = (websiteId?: string) => `${AUDIT_NOTIFICATIONS_PATH}/history${qs({ websiteId })}`;
export const retentionPath = (websiteId?: string) => `${AUDIT_RETENTION_PATH}${qs({ websiteId })}`;
export const cleanupStatusPath = (websiteId?: string) => `${AUDIT_RETENTION_PATH}/cleanup-status${qs({ websiteId })}`;
export const cleanupHistoryPath = (websiteId?: string) => `${AUDIT_RETENTION_PATH}/cleanup-history${qs({ websiteId })}`;

// GAP-09: the schedule form moved to the On-Page SEO Settings page (PUT crawl-settings); this module keeps the read-side helpers.

/** "Weekly on Monday at 09:00" / "Monthly on day 15 at 09:00" (GAP-30) for the summary, the list and the detail page. */
export function frequencyText(s: { frequency: AsFrequency; dayOfWeek: number | null; dayOfMonth?: number | null; timeOfDay: string | null }): string {
  const at = s.timeOfDay ? ` at ${s.timeOfDay}` : '';
  if (s.frequency === 'Monthly') return `Monthly on day ${s.dayOfMonth ?? '—'}${at}`;
  return s.frequency === 'Weekly' ? `Weekly on ${DAYS_OF_WEEK[s.dayOfWeek ?? 0] ?? '—'}${at}` : `Daily${at}`;
}

/**
 * Zones offered in a timezone picker: UTC, the saved zone, then the browser's IANA list (deduplicated). Still used by the
 * Performance schedule tab after the GAP-09 move of the audit schedule form.
 */
export function timezones(saved: string): string[] {
  const intl = Intl as unknown as { supportedValuesOf?: (key: string) => string[] };
  let zones: string[] = [];
  try {
    zones = intl.supportedValuesOf?.('timeZone') ?? [];
  } catch {
    zones = [];
  }
  return Array.from(new Set(['UTC', saved, ...zones].filter(Boolean)));
}

// ---- Retention ----

export const RETENTION_FIELDS = ['snapshotRetentionDays', 'pageDataRetentionDays', 'comparisonRetentionDays'] as const;
export type RetentionDraft = Record<(typeof RETENTION_FIELDS)[number], string> & { autoCleanupEnabled: boolean };
export const ABSOLUTE_MAX_DAYS = 3650;
export const daysLabel = (d: number): string => `${d.toLocaleString()} days`;

export const retentionDraft = (p: ArPolicy): RetentionDraft => ({
  snapshotRetentionDays: String(p.snapshotRetentionDays), pageDataRetentionDays: String(p.pageDataRetentionDays), comparisonRetentionDays: String(p.comparisonRetentionDays),
  autoCleanupEnabled: p.autoCleanupEnabled,
});

export const toRetentionRequest = (d: RetentionDraft): ArSaveRequest => ({
  snapshotRetentionDays: Number(d.snapshotRetentionDays), pageDataRetentionDays: Number(d.pageDataRetentionDays), comparisonRetentionDays: Number(d.comparisonRetentionDays),
  autoCleanupEnabled: d.autoCleanupEnabled,
});

/** Same bounds as the backend: each period between its minimum and the plan maximum; page data cannot outlive the snapshots. */
export function validateRetention(d: RetentionDraft, p: ArPolicy): Partial<Record<(typeof RETENTION_FIELDS)[number], string>> {
  const max = Math.min(p.planMaxDays ?? ABSOLUTE_MAX_DAYS, ABSOLUTE_MAX_DAYS);
  const mins = { snapshotRetentionDays: p.minSnapshotDays, pageDataRetentionDays: p.minPageDataDays, comparisonRetentionDays: p.minComparisonDays };
  const e: Partial<Record<(typeof RETENTION_FIELDS)[number], string>> = {};
  for (const f of RETENTION_FIELDS) {
    const n = Number(d[f]);
    if (d[f].trim() === '' || !Number.isInteger(n) || n < mins[f] || n > max) e[f] = `Enter a whole number of days between ${mins[f]} and ${max}.`;
  }
  if (!e.pageDataRetentionDays && !e.snapshotRetentionDays && Number(d.pageDataRetentionDays) > Number(d.snapshotRetentionDays)) {
    e.pageDataRetentionDays = 'Detailed page data cannot be kept longer than the audit snapshots.';
  }
  return e;
}

/** A change can cause cleanup when any retention period gets shorter or automatic cleanup is switched on. */
export function retentionNeedsConfirm(current: ArPolicy, next: ArSaveRequest): boolean {
  return next.snapshotRetentionDays < current.snapshotRetentionDays || next.pageDataRetentionDays < current.pageDataRetentionDays
    || next.comparisonRetentionDays < current.comparisonRetentionDays || (!current.autoCleanupEnabled && next.autoCleanupEnabled);
}

// ---- Errors ----

/** Plan, permission, conflict and validation errors in words; field errors arrive flattened into one string, so they show form-level. */
export function auditErrorMessage(e: unknown): string {
  switch (httpStatusOf(e)) {
    case 402: return `Your plan limit has been reached. ${toErrorMessage(e)}`.trim();
    case 403: return 'You do not have permission to do this.';
    case 404: return 'This item could not be found. Refresh and try again.';
    case 409: return `This conflicts with the current state. ${toErrorMessage(e)}`.trim();
    default: return toErrorMessage(e);
  }
}
