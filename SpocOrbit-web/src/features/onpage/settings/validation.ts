import type { CrawlSettings } from '../../../types/crawlSettings';
import { isEmail } from '../../auth/validation';
import { type SettingsDraft, type SettingsSectionId, splitPatterns } from './lib';

// DG-ON-016-FE: client-side checks before Save. The backend stays authoritative (422 / 402 are shown as returned).

export type SettingsErrors = Partial<Record<
  'frequency' | 'dayOfWeek' | 'dayOfMonth' | 'timeOfDay' | 'timezone' | 'modules' | 'sitemapUrl' | 'source' | 'maxPages' | 'maxDepth' | 'includePatterns' | 'excludePatterns' | 'retryMaxAttempts' | 'retryDelaySeconds' | 'reportRecipients',
  string
>>;

/** Which sub-section each field belongs to (used to jump to the first error). */
export const ERROR_SECTION: Record<keyof SettingsErrors, SettingsSectionId> = {
  frequency: 'crawl-schedule', dayOfWeek: 'crawl-schedule', dayOfMonth: 'crawl-schedule', timeOfDay: 'crawl-schedule', timezone: 'crawl-schedule',
  modules: 'auto-run-modules',
  source: 'crawl-scope', sitemapUrl: 'crawl-scope', maxPages: 'crawl-scope', maxDepth: 'crawl-scope', includePatterns: 'crawl-scope', excludePatterns: 'crawl-scope',
  retryMaxAttempts: 'advanced-settings', retryDelaySeconds: 'advanced-settings',
  reportRecipients: 'notifications',
};

/**
 * DG-ON-017-FE: checks one recipient before it is added (usability only; the backend decides who is an authorized member).
 * Returns the error text, or undefined when the address can be added.
 */
export function recipientError(email: string, current: string[], max: number): string | undefined {
  const v = email.trim();
  if (!v) return 'Enter an email address.';
  if (!isEmail(v)) return 'Enter a valid email address, for example name@company.com.';
  if (current.some((r) => r.toLowerCase() === v.toLowerCase())) return `${v} is already a recipient.`;
  if (current.length >= max) return `You can add at most ${max} recipients.`;
  return undefined;
}

export const MAX_PATTERNS = 20;
export const MAX_PATTERN_LENGTH = 200;
const TIME_RE = /^([01]\d|2[0-3]):[0-5]\d$/;
const isInt = (v: string) => /^\d+$/.test(v.trim());

function patternError(raw: string): string | undefined {
  const list = splitPatterns(raw);
  if (list.length > MAX_PATTERNS) return `Enter at most ${MAX_PATTERNS} patterns.`;
  const bad = list.find((p) => !p.startsWith('/') || /\s/.test(p) || p.length > MAX_PATTERN_LENGTH);
  return bad ? `"${bad}" is not a valid pattern. Each pattern starts with "/", has no spaces and is at most ${MAX_PATTERN_LENGTH} characters (use * as a wildcard).` : undefined;
}

function isHttpUrl(v: string): boolean {
  try {
    const u = new URL(v);
    return u.protocol === 'http:' || u.protocol === 'https:';
  } catch {
    return false;
  }
}

export function validateSettings(d: SettingsDraft, s: CrawlSettings): SettingsErrors {
  const e: SettingsErrors = {};

  if (d.enabled) {
    if (!d.frequency || !s.schedule.supportedFrequencies.includes(d.frequency)) e.frequency = 'Choose a frequency.';
    if (d.frequency === 'Weekly' && !d.dayOfWeek) e.dayOfWeek = 'Choose a day of the week.';
    if (d.frequency === 'Monthly' && !d.dayOfMonth) e.dayOfMonth = 'Choose a day of the month.'; // GAP-30
    if (!TIME_RE.test(d.timeOfDay)) e.timeOfDay = 'Choose a time.';
    if (!d.timezone) e.timezone = 'Choose a timezone.';
    if (d.modules.length === 0) e.modules = 'Select at least one module to run automatically.';
  }

  const source = s.scope.sources.find((o) => o.code === d.source);
  if (source && !source.available) e.source = source.reason ?? 'This crawl source is not available.';
  if (d.source === 'Sitemap') {
    if (!d.sitemapUrl.trim()) e.sitemapUrl = 'Enter the XML sitemap URL.';
    else if (!isHttpUrl(d.sitemapUrl.trim())) e.sitemapUrl = 'Enter a full URL starting with http:// or https://.';
  }
  if (d.source === 'DiscoveredUrls' && s.scope.discoveredUrlCount === 0) e.source = 'No discovered URLs yet. Run a crawl first or choose another source.';

  if (!isInt(d.maxPages) || Number(d.maxPages) < 1) e.maxPages = 'Enter a whole number of pages (at least 1).';
  else if (Number(d.maxPages) > s.scope.planMaxPages) e.maxPages = `Your plan allows at most ${s.scope.planMaxPages.toLocaleString()} pages per crawl.`;

  if (!isInt(d.maxDepth) || Number(d.maxDepth) < 1 || Number(d.maxDepth) > s.scope.maxDepthLimit) e.maxDepth = `Choose a depth between 1 and ${s.scope.maxDepthLimit}.`;

  const inc = patternError(d.includePatterns);
  if (inc) e.includePatterns = inc;
  const exc = patternError(d.excludePatterns);
  if (exc) e.excludePatterns = exc;

  if (d.retryFailedPages && s.execution.retryMaxAttempts != null && (!isInt(d.retryMaxAttempts) || Number(d.retryMaxAttempts) < 1)) {
    e.retryMaxAttempts = 'Enter the number of retry attempts (at least 1).';
  }
  if (d.retryFailedPages && s.execution.retryDelaySeconds != null && !isInt(d.retryDelaySeconds)) {
    e.retryDelaySeconds = 'Enter the delay in whole seconds.';
  }

  // DG-ON-017-FE: recipients loaded from the backend are not re-checked when they cannot be edited.
  if (s.emailReport?.canManageRecipients) {
    const bad = d.reportRecipients.find((r) => !isEmail(r));
    if (bad) e.reportRecipients = `${bad} is not a valid email address.`;
    else if (d.reportRecipients.length > s.emailReport.maxRecipients) e.reportRecipients = `You can add at most ${s.emailReport.maxRecipients} recipients.`;
  }
  return e;
}
