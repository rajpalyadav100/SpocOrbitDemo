import { describe, it, expect } from 'vitest';
import { affectedFiltersFromUrl, backToIssuesPath, canChangeStatus, exportParamsFromUrl, filtersFromUrl, fixTaskPath, pageAffected, statusActions, statusLabel } from './lib';
import * as fx from './linksImages.fixtures';

describe('linksImages lib (DG-ON-007)', () => {
  it('reads only allowed filter values from the URL, sets the issue type per tab and maps the export scope', () => {
    const p = new URLSearchParams('q=old&status=Open&severity=Bogus&category=Images&rule=LINK-001&linkStatus=4xx&redirect=true');

    expect(filtersFromUrl('link-issues', p)).toEqual({ search: 'old', type: 'Link', status: 'Open', severity: undefined, category: undefined, ruleCode: 'LINK-001' });
    expect(filtersFromUrl('image-issues', p)).toEqual(expect.objectContaining({ type: 'Image', category: 'Images', ruleCode: undefined }));
    expect(filtersFromUrl('internal-links', p)).toEqual(expect.objectContaining({ status: '4xx', redirecting: 'true' }));
    expect(exportParamsFromUrl('internal-links', p).scope).toBe('links');
    expect(exportParamsFromUrl('image-issues', p)).toEqual(expect.objectContaining({ scope: 'issues', type: 'Image' }));
  });

  it('offers the unified status changes plus Ignore This Run for an Open rule, Reopen for a set status, and nothing without a write role (GAP-10/GAP-18)', () => {
    expect(statusActions(fx.issue())).toEqual(['InReview', 'Accepted', 'Fixed', 'IgnoredThisRun', 'Ignored']);
    expect(statusActions(fx.issue({ status: 'InReview' }))).toEqual(['Accepted', 'Fixed', 'IgnoredThisRun', 'Ignored', 'Open']);
    expect(statusActions(fx.issue({ status: 'Fixed' }))).toEqual(['Open']);
    expect(statusActions(fx.issue({ status: 'IgnoredThisRun' }))).toEqual(['Open']);
    expect(statusActions(fx.issue({ status: 'Ignored' }))).toEqual(['Open']);
    expect(statusActions(fx.issue({ status: 'Resolved' }))).toEqual([]);
    expect(statusLabel('Fixed')).toBe('Fixed (unverified)');
    expect(canChangeStatus([])).toBe(false);
    expect(canChangeStatus(['Member'])).toBe(true);
  });

  it('builds the Fix Center link with the issue reference, and the Back link from the saved query', () => {
    expect(fixTaskPath(fx.issue(), 'w1', 'a1')).toBe('/fix-center/rules/LINK-001?websiteId=w1&auditId=a1&issueId=' + fx.ISSUE + '&source=links-images');
    expect(fixTaskPath(fx.issue({ ruleCode: 'x' }), 'w1', 'a1')).toBeNull();
    expect(backToIssuesPath(new URLSearchParams({ from: 'tab=images&page=3' }))).toBe('/on-page-seo/links-images?tab=images&page=3');
  });

  it('searches, filters by HTTP class and pages the affected pages array', () => {
    const all = fx.detail().affectedPages;
    expect(pageAffected(all, { pageNumber: 1, pageSize: 10, status: '5xx' }).items).toHaveLength(1);
    expect(pageAffected(all, { pageNumber: 1, pageSize: 10, search: 'ABOUT' }).items[0].url).toContain('/about');
    expect(pageAffected(all, { pageNumber: 2, pageSize: 1 }).items).toEqual([all[1]]);
    expect(affectedFiltersFromUrl(new URLSearchParams('status=4xx&q=%20x%20'))).toEqual({ search: 'x', status: '4xx' });
  });
});
