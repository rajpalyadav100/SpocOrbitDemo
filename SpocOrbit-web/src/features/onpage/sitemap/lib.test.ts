import { describe, it, expect } from 'vitest';
import { backToSitemapsPath, buildInsights, chosenSitemap, filtersFromUrl, pageAffected, sourceFileName, stateLabel } from './lib';
import { comparison, indexFile, issueDetail, sitemap, summary } from './sitemap.fixtures';

const qs = (s: string) => new URLSearchParams(s);

describe('sitemap lib (FE-ON-008)', () => {
  it('filtersFromUrl keeps only values the tab\'s endpoint accepts', () => {
    expect(filtersFromUrl('urls', qs('q= a &status=Warning&indexability=Bogus&canonical=Conflict&severity=Error'))).toEqual({
      search: 'a', status: 'Warning', indexability: undefined, canonicalStatus: 'Conflict',
    });
    expect(filtersFromUrl('issues', qs('severity=Warning&rule=SM-011&status=Open'))).toEqual({ search: undefined, severity: 'Warning', ruleCode: 'SM-011' });
    expect(filtersFromUrl('indexability', qs('crawl=false'))).toMatchObject({ foundInCrawl: 'false' });
  });

  it('the URL tabs show the chosen file, else the first URL set with URLs', () => {
    const list = [indexFile(), sitemap()];
    expect(chosenSitemap(list, null)?.id).toBe(sitemap().id);
    expect(chosenSitemap(list, indexFile().id)?.id).toBe(indexFile().id);
    expect(chosenSitemap([], null)).toBeUndefined();
  });

  it('backToSitemapsPath restores the dashboard query, else falls back to the tab with the website and audit', () => {
    expect(backToSitemapsPath(qs('websiteId=w&auditId=a&from=tab%3Dissues%26severity%3DError'))).toBe('/on-page-seo/sitemaps?tab=issues&severity=Error');
    expect(backToSitemapsPath(qs('websiteId=w&auditId=a'), 'issues')).toBe('/on-page-seo/sitemaps?tab=issues&websiteId=w&auditId=a');
  });

  it('pages and searches the issue\'s affected URLs on the returned array', () => {
    const all = issueDetail().affectedUrls;
    expect(pageAffected(all, { pageNumber: 1, pageSize: 1 })).toMatchObject({ totalCount: 2, totalPages: 2, items: [all[0]] });
    expect(pageAffected(all, { pageNumber: 1, pageSize: 10, search: 'invalid tag' }).items).toEqual([all[1]]);
  });

  it('builds insights from the backend counts only, and leaves out a sentence whose count is unavailable', () => {
    const texts = buildInsights(summary(), comparison()).map((i) => i.text);
    expect(texts).toContain('406 URL issues found (299 warnings, 107 errors).');
    expect(texts).toContain('2,184 URLs are in the sitemap but were not discovered in the crawl.');
    expect(texts).toContain('87 sitemap URLs conflict with their canonical URL.');

    const none = buildInsights(summary({ sitemapOnlyCount: null, crawlOnlyCount: null, comparisonState: 'Unavailable' }), null).map((i) => i.text);
    expect(none.some((t) => /sitemap but were not discovered|crawled but are not listed/.test(t))).toBe(false);
    expect(stateLabel('NotEvaluated')).toBe('Not yet processed');
  });
});

// Design gap 7: download name of a stored sitemap source.
describe('sourceFileName', () => {
  it('uses the last path segment, adds .xml, marks a cut file and drops unsafe characters', () => {
    expect(sourceFileName('https://example.com/sitemaps/pages.xml', false)).toBe('pages.xml');
    expect(sourceFileName('https://example.com/sitemap_index', false)).toBe('sitemap_index.xml');
    expect(sourceFileName('https://example.com/pages.xml', true)).toBe('pages-partial.xml');
    expect(sourceFileName('https://example.com/', false)).toBe('sitemap.xml');
    expect(sourceFileName('https://example.com/a%20b.xml', false)).toBe('a_20b.xml');
  });
});
