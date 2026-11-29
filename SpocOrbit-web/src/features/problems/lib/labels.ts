import type { ProblemChangeStatus } from '../../../types/problems';

// DG-PROB-001 FE: the repo has no i18n layer, so labels live here (same approach as accessibility/copy.ts).

const CHANGE_LABELS: Record<ProblemChangeStatus, string> = {
  Baseline: 'Found in first scan',
  New: 'New',
  Unchanged: 'Ongoing',
  Regressed: 'Regressed',
  Resolved: 'Resolved',
  NotRechecked: 'Not rechecked',
};

const CHANGE_HELP: Partial<Record<ProblemChangeStatus, string>> = {
  Resolved: 'Not found in the latest scan',
  NotRechecked: 'The page was not checked in the latest scan',
};

export const changeLabel = (s: ProblemChangeStatus | string): string => CHANGE_LABELS[s as ProblemChangeStatus] ?? s;
export const changeHelp = (s: ProblemChangeStatus | string): string => CHANGE_HELP[s as ProblemChangeStatus] ?? '';

/** 'wcag:1.1.1' → 'WCAG 1.1.1', 'level:A' → 'Level A'; anything else is shown as given. */
export function tagLabel(tag: string): string {
  const [kind, ...rest] = tag.split(':');
  const value = rest.join(':');
  if (!value) return tag;
  if (kind.toLowerCase() === 'wcag') return `WCAG ${value}`;
  if (kind.toLowerCase() === 'level') return `Level ${value}`;
  return `${kind.charAt(0).toUpperCase()}${kind.slice(1)}: ${value}`;
}

export const sourceLabel = (source: string): string => (source === 'Seo' ? 'SEO' : source);

const UNITS: Array<[Intl.RelativeTimeFormatUnit, number]> = [
  ['year', 31_536_000], ['month', 2_592_000], ['day', 86_400], ['hour', 3_600], ['minute', 60],
];

/** "3 days ago". The absolute date is always rendered next to it by the caller. */
export function relativeTime(iso: string, now: number = Date.now()): string {
  const seconds = Math.round((new Date(iso).getTime() - now) / 1000);
  const rtf = new Intl.RelativeTimeFormat('en', { numeric: 'auto' });
  for (const [unit, size] of UNITS) {
    if (Math.abs(seconds) >= size) return rtf.format(Math.round(seconds / size), unit);
  }
  return 'just now';
}

export const formatDate = (iso: string | null | undefined): string => (iso ? new Date(iso).toLocaleString() : '—');
