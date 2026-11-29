import { describe, it, expect } from 'vitest';
import { toDraft } from './lib';
import { recipientError, validateSettings } from './validation';
import { settings } from './settings.fixtures';

// DG-ON-016-FE: schedule, scope, page-limit, depth and pattern rules.

describe('validateSettings (DG-ON-016-FE)', () => {
  const s = settings();

  it('accepts the saved settings', () => {
    expect(validateSettings(toDraft(s), s)).toEqual({});
  });

  it('requires a day for weekly schedules and a sitemap URL for the sitemap source', () => {
    const e = validateSettings({ ...toDraft(s), dayOfWeek: '', source: 'Sitemap', sitemapUrl: '' }, s);
    expect(e.dayOfWeek).toBeDefined();
    expect(e.sitemapUrl).toBe('Enter the XML sitemap URL.');
  });

  it('GAP-30: requires a day of month for monthly schedules', () => {
    const m = settings({ schedule: { ...s.schedule, supportedFrequencies: ['Weekly', 'Monthly'] } });
    expect(validateSettings({ ...toDraft(m), frequency: 'Monthly', dayOfMonth: '' }, m).dayOfMonth).toBe('Choose a day of the month.');
    expect(validateSettings({ ...toDraft(m), frequency: 'Monthly', dayOfMonth: '15' }, m)).toEqual({});
  });

  it('rejects a page limit above the plan allowance and a depth outside the backend limit', () => {
    const e = validateSettings({ ...toDraft(s), maxPages: '26', maxDepth: '9' }, s);
    expect(e.maxPages).toBe('Your plan allows at most 25 pages per crawl.');
    expect(e.maxDepth).toBe('Choose a depth between 1 and 5.');
  });

  it('DG-ON-017-FE: checks recipient format, case-insensitive duplicates and the recipient limit', () => {
    expect(recipientError('bad@', ['a@x.com'], 10)).toMatch(/valid email/);
    expect(recipientError('A@X.com', ['a@x.com'], 10)).toBe('A@X.com is already a recipient.');
    expect(recipientError('b@x.com', ['a@x.com'], 1)).toBe('You can add at most 1 recipients.');
    expect(recipientError('b@x.com', ['a@x.com'], 10)).toBeUndefined();
    expect(validateSettings({ ...toDraft(s), reportRecipients: ['nope'] }, s).reportRecipients).toBe('nope is not a valid email address.');
  });

  it('rejects malformed include/exclude patterns', () => {
    const e = validateSettings({ ...toDraft(s), includePatterns: '/blog/*, docs', excludePatterns: '/admin/*' }, s);
    expect(e.includePatterns).toContain('"docs"');
    expect(e.excludePatterns).toBeUndefined();
  });
});
