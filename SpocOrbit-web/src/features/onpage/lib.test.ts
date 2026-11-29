import { describe, it, expect } from 'vitest';
import { crawlBreakdownRows, crawlIndexability, crawlPageView, formatPercent, latestCompletedJobId, pagesOfLimit, urlStatusRows } from './lib';
import type { TechnicalSummary } from '../../types/technicalSeo';

// FE-CRAWL-LIMIT-001: page counts come from one job's backend fields only.
describe('crawlPageView', () => {
  it('shows 8 fetched against a 25-page limit', () => {
    const v = crawlPageView({ pagesCrawled: 8, pagesFetched: 8, pageLimit: 25, limitReached: false });
    expect(pagesOfLimit(v.fetched!, v.limit)).toBe('8 / 25 pages');
    expect(v.limitReached).toBe(false);
  });

  it('uses the unique fetched count, so duplicates do not inflate it', () => {
    const v = crawlPageView({ pagesCrawled: 49, pagesFetched: 8, pageLimit: 25 });
    expect(v.fetched).toBe(8);
  });

  it('reports limit reached only from the backend flag, and skipped only when sent', () => {
    expect(crawlPageView({ pagesFetched: 25, pageLimit: 25, limitReached: true, skippedByPlanLimit: 12 }))
      .toEqual({ fetched: 25, limit: 25, limitReached: true, skippedByLimit: 12 });
    expect(crawlPageView({ pagesFetched: 25, pageLimit: 25 })).toEqual({ fetched: 25, limit: 25, limitReached: false, skippedByLimit: null });
  });

  it('falls back to pagesCrawled for an older payload', () => {
    expect(crawlPageView({ pagesCrawled: 8 })).toEqual({ fetched: 8, limit: null, limitReached: false, skippedByLimit: null });
  });
});

describe('crawlBreakdownRows', () => {
  it('lists only the metrics the API sent and derives nothing', () => {
    const legacy = { discovered: 10, queued: 0, crawled: 8, skipped: 0, failed: 1 };
    expect(crawlBreakdownRows(legacy).map((r) => r.key)).toEqual(['discovered', 'fetched', 'failed']);

    const full = { ...legacy, uniqueEligible: 9, duplicates: 41, skippedByPlanLimit: 0 };
    expect(crawlBreakdownRows(full).map((r) => [r.key, r.count])).toEqual([
      ['discovered', 10], ['uniqueEligible', 9], ['fetched', 8], ['failed', 1], ['duplicates', 41], ['skippedByPlanLimit', 0],
    ]);
    // With the detailed breakdown present, the donut no longer invents an "Other" slice.
    expect(urlStatusRows(full).some((r) => r.status === 'Other')).toBe(false);
  });
});

// The API drops null fields (WhenWritingNull), so a null percentage can arrive as undefined.
describe('formatPercent', () => {
  it('formats numbers and shows a dash for null or missing values', () => {
    expect(formatPercent(12.345)).toBe('12.3%');
    expect(formatPercent(null)).toBe('—');
    expect(formatPercent(undefined)).toBe('—');
  });
});

// Design gap 1: Crawl & Discovery indexability from the Technical SEO summary.
describe('crawlIndexability', () => {
  const summary = (over: Partial<TechnicalSummary>): TechnicalSummary => ({
    auditId: 'a', status: 'Completed', rulesEvaluated: 1, pagesAnalyzed: 1, errors: 0, warnings: 0, info: 0, indexabilityScore: null,
    changes: null, categories: [], indexability: [], ...over,
  });

  it('keeps the four groups of the design and adds every other class to Other', () => {
    const rows = crawlIndexability(summary({
      indexability: [
        { type: 'Indexable', pages: 10, percentage: 50 }, { type: 'Noindex', pages: 4, percentage: 20 },
        { type: 'Canonical conflict', pages: 3, percentage: 15 }, { type: 'Redirected', pages: 2, percentage: 10 }, { type: 'Other', pages: 1, percentage: 5 },
      ],
    }));
    expect(rows?.map((r) => [r.category, r.count])).toEqual([['Indexable', 10], ['Noindex', 4], ['Nofollow', 0], ['Other', 6]]);
  });

  it('is null (not zeros) until the audit has a completed evaluation', () => {
    expect(crawlIndexability(null)).toBeNull();
    expect(crawlIndexability(summary({ status: 'Running', indexability: [{ type: 'Indexable', pages: 1, percentage: 100 }] }))).toBeNull();
    expect(crawlIndexability(summary({ indexability: [] }))).toBeNull();
  });

  it('takes the newest completed job from the history', () => {
    expect(latestCompletedJobId([{ jobId: 'r', status: 'Running' }, { jobId: 'c1', status: 'Completed' }, { jobId: 'c2', status: 'Completed' }])).toBe('c1');
    expect(latestCompletedJobId([{ jobId: 'f', status: 'Failed' }])).toBeUndefined();
  });
});
