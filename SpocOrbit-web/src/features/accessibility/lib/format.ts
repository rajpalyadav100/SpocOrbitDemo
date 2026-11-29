import type { A11yPageStatus, A11yRule } from '../../../types/a11y';

const GUIDANCE_HOSTS = new Set(['dequeuniversity.com', 'www.w3.org']);

function parse(url: string | null | undefined): URL | null {
  if (!url) return null;
  try {
    return new URL(url);
  } catch {
    return null;
  }
}

/** Client-side mirror of the backend check: https + exact host only, no embedded credentials. */
export function isAllowedGuidanceUrl(url: string | null | undefined): boolean {
  const u = parse(url);
  return !!u && u.protocol === 'https:' && GUIDANCE_HOSTS.has(u.hostname) && !u.username && !u.password;
}

/** Customer page URLs are only ever linked when http(s); anything else renders as plain text. */
export function isSafeExternalPageUrl(url: string | null | undefined): boolean {
  const u = parse(url);
  return !!u && (u.protocol === 'http:' || u.protocol === 'https:');
}

export const formatTarget = (target: string[]): string => target.join(' › ');

export function shortenUrlMiddle(url: string, max = 60): string {
  if (url.length <= max) return url;
  const keep = max - 1;
  const head = Math.ceil(keep / 2);
  return `${url.slice(0, head)}…${url.slice(url.length - (keep - head))}`;
}

export function durationText(ms: number | null): string {
  return ms === null || ms === undefined ? '—' : `${(ms / 1000).toFixed(1)} s`;
}

/** "1.4.3 · AA" style text for a rule; titles of criteria are not in the rules API. */
export function ruleWcagText(rule: Pick<A11yRule, 'wcagCriteria' | 'wcagLevel' | 'isBestPractice'> | undefined): string {
  if (!rule) return '—';
  if (rule.isBestPractice && rule.wcagCriteria.length === 0) return 'Best practice';
  const level = rule.wcagLevel === 'BestPractice' ? 'Best practice' : rule.wcagLevel;
  return [rule.wcagCriteria.join(', '), level].filter(Boolean).join(' · ') || '—';
}

const FAILED_REASONS: Record<string, string> = {
  A11Y_TIMEOUT: 'The page took too long to check (over 30 seconds).',
  A11Y_PAGE_CRASHED: 'The page stopped responding while being checked.',
  A11Y_RESULT_TOO_LARGE:
    'The page produced too many results to store. Check it with a browser extension or split it into smaller pages.',
  A11Y_INJECTION_FAILED: "The checker couldn't run on this page (the page may block scripts).",
};
const GENERIC_FAILURE = 'Something went wrong while checking this page. It will be retried on the next scan.';

const SKIPPED_REASONS: Partial<Record<A11yPageStatus, string>> = {
  SkippedUnverified: 'Verify ownership of this website to check all pages.',
  SkippedNotEntitled: "Accessibility checks aren't included in your plan.",
  SkippedNotHtml: 'Not an HTML page, or the page returned an error.',
  SkippedPageError: 'Not an HTML page, or the page returned an error.',
  SkippedDisabled: 'Accessibility checks are temporarily turned off.',
};

export function pageReasonText(status: A11yPageStatus, errorCode: string | null): string {
  if (status === 'Failed') return (errorCode && FAILED_REASONS[errorCode]) || GENERIC_FAILURE;
  return SKIPPED_REASONS[status] ?? '';
}
