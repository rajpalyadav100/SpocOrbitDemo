import type { DashboardRange } from '../../types/dashboard';

/** Shown wherever a figure is unavailable. Never a 0. */
export const UNAVAILABLE = '—';

export const RANGE_OPTIONS: { value: DashboardRange; label: string }[] = [
  { value: 7, label: 'Last 7 Days' },
  { value: 30, label: 'Last 30 Days' },
  { value: 90, label: 'Last 90 Days' },
];

export type HealthBand = 'good' | 'needs' | 'issues' | 'critical';

export const HEALTH_BANDS: { key: HealthBand; label: string; range: string }[] = [
  { key: 'good', label: 'Good', range: '90–100' },
  { key: 'needs', label: 'Needs Work', range: '70–89' },
  { key: 'issues', label: 'Issues', range: '50–69' },
  { key: 'critical', label: 'Critical', range: '<50' },
];

export function healthBand(score: number): HealthBand {
  if (score >= 90) return 'good';
  if (score >= 70) return 'needs';
  if (score >= 50) return 'issues';
  return 'critical';
}

export function fmtCount(n: number | null | undefined): string {
  return n === null || n === undefined ? UNAVAILABLE : n.toLocaleString();
}

const DAY_MS = 86_400_000;
const DATE = new Intl.DateTimeFormat('en-US', { month: 'short', day: '2-digit', year: 'numeric' });

/** "Jan 01, 2026 – Jan 30, 2026" for the selected range ending now. */
export function formatPeriod(range: DashboardRange, now = Date.now()): string {
  return `${DATE.format(new Date(now - range * DAY_MS))} – ${DATE.format(new Date(now))}`;
}

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return UNAVAILABLE;
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? UNAVAILABLE : d.toLocaleString();
}

/** Date only, for tight table cells. */
export function formatDate(iso: string | null | undefined): string {
  if (!iso) return UNAVAILABLE;
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? UNAVAILABLE : d.toLocaleDateString();
}

export function formatDay(iso: string): string {
  return new Date(`${iso}T00:00:00Z`).toLocaleDateString('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' });
}

/** A round upper bound for the chart's y axis. */
export function niceMax(n: number): number {
  if (n <= 5) return 5;
  const pow = 10 ** Math.floor(Math.log10(n));
  return Math.ceil(n / pow) * pow;
}
