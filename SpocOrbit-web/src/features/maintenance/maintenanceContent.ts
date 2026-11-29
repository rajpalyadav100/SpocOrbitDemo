import type { IconComponent } from '../../components/icons';
import { Layers, Rocket, ShieldCheck } from '../../components/icons';
import {
  CONTACT_PATH,
  COOKIE_POLICY_PATH,
  HELP_PATH,
  LEGACY_COOKIE_PATH,
  LEGACY_PRIVACY_PATH,
  LEGACY_REFUND_PATH,
  MAINTENANCE_PATH,
  PRIVACY_PATH,
  REFUND_POLICY_PATH,
  SECURITY_PATH,
  SITEMAP_PATH,
  TERMS_PATH,
} from '../../components/publicNav';
import type { MaintenanceInfo } from '../../types';
import type { FinalCtaContent } from '../marketing/marketingTypes';

/** FE-MNT-001: copy for the maintenance page. Schedule values always come from the backend, never from here. */

export const MAINTENANCE_HERO = {
  titleLead: 'We’re Under',
  titleAccent: 'Maintenance',
  description:
    'SpocOrbit is currently undergoing scheduled maintenance to improve performance, security, and your overall experience.',
  /** Cropped from the approved reference (FE-MNT-001-NOTES.md); replace with the designer's source at the same path. */
  illustration: {
    src: '/marketing/maintenance/maintenance-hero.webp',
    width: 880,
    height: 400,
    alt: 'SpocOrbit robot in a safety helmet holding a wrench beside a laptop showing maintenance gears, a traffic cone and a barricade',
  },
};

export const MAINTENANCE_CARDS = {
  downtimeTitle: 'Expected Downtime',
  durationTitle: 'Estimated Duration',
  loading: 'Checking schedule…',
  downtimeMissing: 'Schedule to be confirmed',
  durationMissing: 'To be confirmed',
};

export interface HappeningItem {
  title: string;
  description: string;
  icon: IconComponent;
}

export const MAINTENANCE_HAPPENING = {
  title: 'What’s Happening?',
  description: 'We’re working on system updates, performance improvements, and new features.',
  items: [
    { title: 'Better Performance', description: 'Faster and more reliable experience.', icon: Rocket },
    { title: 'Enhanced Security', description: 'Latest security updates to keep your data safe.', icon: ShieldCheck },
    { title: 'New Improvements', description: 'Updates and features to serve you better.', icon: Layers },
  ] as HappeningItem[],
};

export const MAINTENANCE_ACTIONS = {
  notify: 'Notify Me When It’s Back',
  status: 'Check System Status',
  checking: 'Checking…',
  stillActive: 'Maintenance is still in progress. Please check back soon.',
  restored: 'Good news! SpocOrbit services have been restored.',
  continue: 'Continue to SpocOrbit',
  /** Generic on purpose: never echo server or exception text. */
  failed: 'We couldn’t reach the status service. Please try again in a moment.',
};

export const NOTIFY_DIALOG = {
  title: 'Get notified when we’re back',
  intro: 'Leave your email and we’ll let you know as soon as SpocOrbit is available again.',
  label: 'Email address',
  placeholder: 'you@company.com',
  submit: 'Notify Me',
  saving: 'Saving…',
  cancel: 'Cancel',
  close: 'Close',
  required: 'Email is required.',
  invalid: 'Enter a valid email address.',
  /** Shown only after the backend confirms (its own message wins when present). */
  success: 'Thanks! We’ll email you as soon as SpocOrbit is back.',
};

export const MAINTENANCE_CTA: FinalCtaContent = {
  title: 'Grow with SpocOrbit',
  description: 'All-in-one SEO, marketing and AI growth platform.',
  cta: 'Start Free Trial',
};

/** Maintenance access policy: registration is unavailable until the backend reports maintenance has ended. */
export const MAINTENANCE_CTA_UNAVAILABLE = 'Sign-ups reopen as soon as maintenance is complete.';

/** sessionStorage key remembering a confirmed registration in this tab, so the dialog doesn't ask twice. */
export const NOTIFY_STORAGE_KEY = 'spocorbit:maintenance-notify';

// ---------- Access policy ----------

/** Public pages that stay reachable during maintenance (legal, trust, status, contact and help). */
const ALLOWED_EXACT = new Set<string>([
  MAINTENANCE_PATH,
  PRIVACY_PATH,
  LEGACY_PRIVACY_PATH,
  TERMS_PATH,
  COOKIE_POLICY_PATH,
  LEGACY_COOKIE_PATH,
  REFUND_POLICY_PATH,
  LEGACY_REFUND_PATH,
  SECURITY_PATH,
  SITEMAP_PATH,
  CONTACT_PATH,
  HELP_PATH,
]);

export function isAllowedDuringMaintenance(pathname: string): boolean {
  const path = pathname.length > 1 ? pathname.replace(/\/+$/, '') : pathname;
  return ALLOWED_EXACT.has(path) || path.startsWith(`${HELP_PATH}/`);
}

// ---------- Schedule formatting ----------

const validDate = (iso?: string | null): Date | null => {
  if (!iso) return null;
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? null : d;
};

/** The backend's IANA zone when the browser knows it, else the visitor's own zone. */
const resolveZone = (zone?: string | null): string | undefined => {
  if (!zone) return undefined;
  try {
    new Intl.DateTimeFormat('en-US', { timeZone: zone });
    return zone;
  } catch {
    return undefined;
  }
};

/** "YYYY-MM-DD" of an instant in a zone (en-CA formats dates that way). */
const dayKey = (d: Date, timeZone?: string): string =>
  new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(d);

const dayLabel = (d: Date, now: Date, timeZone?: string): string => {
  const diff = Math.round((Date.parse(dayKey(d, timeZone)) - Date.parse(dayKey(now, timeZone))) / 86_400_000);
  if (diff === 0) return 'Today';
  if (diff === 1) return 'Tomorrow';
  return new Intl.DateTimeFormat('en-US', { timeZone, weekday: 'short', day: 'numeric', month: 'short' }).format(d);
};

const timeOf = (d: Date, timeZone?: string): string =>
  new Intl.DateTimeFormat('en-US', { timeZone, hour: 'numeric', minute: '2-digit', hour12: true }).format(d);

/** Abbreviation for the zone: en-US names most zones ("EST"), en-IN names IST; "GMT+x" is the last resort. */
const zoneLabel = (d: Date, timeZone?: string): string => {
  const name = (locale: string) =>
    new Intl.DateTimeFormat(locale, { timeZone, timeZoneName: 'short' }).formatToParts(d).find((p) => p.type === 'timeZoneName')?.value ?? '';
  const us = name('en-US');
  if (!us.startsWith('GMT')) return us;
  const inLabel = name('en-IN');
  return inLabel && !inLabel.startsWith('GMT') ? inLabel : us;
};

/** "Today, 10:00 PM – 11:30 PM (IST)"; the end day is repeated only when it differs. Null when the window is unknown. */
export function formatMaintenanceWindow(info: MaintenanceInfo | null, now: Date = new Date()): string | null {
  const start = validDate(info?.startsAtUtc);
  const end = validDate(info?.endsAtUtc);
  if (!start || !end || end <= start) return null;
  const tz = resolveZone(info?.timeZone);
  const startDay = dayLabel(start, now, tz);
  const sameDay = dayKey(start, tz) === dayKey(end, tz);
  const endText = sameDay ? timeOf(end, tz) : `${dayLabel(end, now, tz)}, ${timeOf(end, tz)}`;
  return `${startDay}, ${timeOf(start, tz)} – ${endText} (${zoneLabel(start, tz)})`;
}

const plural = (n: number, unit: string) => `${n} ${unit}${n === 1 ? '' : 's'}`;

/** "~ 1 hour 30 minutes" from the configured window. Null when the window is unknown. */
export function formatMaintenanceDuration(info: MaintenanceInfo | null): string | null {
  const start = validDate(info?.startsAtUtc);
  const end = validDate(info?.endsAtUtc);
  if (!start || !end || end <= start) return null;
  const minutes = Math.round((end.getTime() - start.getTime()) / 60_000);
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  const parts = [h > 0 ? plural(h, 'hour') : '', m > 0 ? plural(m, 'minute') : ''].filter(Boolean);
  return parts.length ? `~ ${parts.join(' ')}` : null;
}
