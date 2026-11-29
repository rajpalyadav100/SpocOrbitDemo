import { describe, expect, it } from 'vitest';
import { HELP_ARTICLES } from './helpContent';
import { categoryCounts, featuredArticles, searchArticles, toHelpFilter } from './helpLib';
import type { HelpFilter } from './helpTypes';

const none: HelpFilter = { q: '', category: null, type: null, topic: null };
const slugs = (f: Partial<HelpFilter>) => searchArticles(HELP_ARTICLES, { ...none, ...f }).map((a) => a.slug);

// FE-HELP-001
describe('helpLib', () => {
  it('searches title, description, category and keywords, case-insensitively', () => {
    expect(slugs({ q: 'WEBSITE AUDIT' })).toContain('how-to-run-a-complete-website-audit'); // title
    expect(slugs({ q: 'actionable fixes' })).toEqual(['how-to-run-a-complete-website-audit']); // description
    expect(slugs({ q: 'billing & plans' })).toEqual(['manage-your-subscription-and-invoices']); // category
    expect(slugs({ q: 'ga4' })).toEqual(['connect-google-search-console-and-analytics']); // keyword
    expect(slugs({ q: 'no-such-help-topic' })).toEqual([]);
  });

  it('filters by category, topic and content type from the URL, ignoring unknown values', () => {
    expect(toHelpFilter(new URLSearchParams('category=bogus&type=pdf&topic=x&q=%20seo%20'))).toEqual({ ...none, q: 'seo' });
    expect(slugs(toHelpFilter(new URLSearchParams('category=integrations')))).toEqual([
      'connect-google-search-console-and-analytics',
      'connect-wordpress-and-shopify',
    ]);
    expect(slugs({ topic: 'getting-started' })).toContain('quick-start-set-up-spocorbit-in-5-minutes');
    expect(slugs({ type: 'video' })).toEqual([]);
  });

  it('computes category counts from the content and orders the featured guides', () => {
    const counts = categoryCounts(HELP_ARTICLES);
    expect(Object.values(counts).reduce((a, b) => a + b, 0)).toBe(HELP_ARTICLES.length);
    expect(counts.integrations).toBe(2);
    expect(featuredArticles(HELP_ARTICLES).map((a) => a.title)).toEqual([
      'Quick Start Guide: Set Up SpocOrbit in 5 Minutes',
      'How to Run a Complete Website Audit',
      'Connect Google Search Console & Analytics',
    ]);
  });
});
