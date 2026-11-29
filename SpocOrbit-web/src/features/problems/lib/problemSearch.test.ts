import { describe, it, expect } from 'vitest';
import { maxPage, parseProblemSearch, problemsPath, toApiFilters, toProblemSearch } from './problemSearch';
import { changeHelp, changeLabel, tagLabel } from './labels';

const GUID = '11111111-1111-1111-1111-111111111111';

describe('problem URL state', () => {
  it('drops unknown or invalid params and defaults to the current-problems view', () => {
    const q = parseProblemSearch(new URLSearchParams(`websiteId=nope,${GUID}&severity=Bogus,Error&change=Nope&page=-3&pageSize=7&sort=evil&q=a`));
    expect(q.websiteId).toEqual([GUID]);
    expect(q.severity).toEqual(['Error']);
    expect(q.change).toEqual([]); // empty = API default (everything except Resolved)
    expect(q.page).toBe(1);
    expect(q.pageSize).toBe(25);
    expect(q.sort).toBe('-severity');
    expect(q.q).toBe(''); // shorter than 2 characters is ignored
  });

  it('round-trips a query and omits defaults', () => {
    const q = parseProblemSearch(new URLSearchParams(`category=Accessibility&change=Resolved&sort=firstSeen&page=3&pageSize=50`));
    expect(toProblemSearch(q).toString()).toBe('category=Accessibility&change=Resolved&sort=firstSeen&page=3&pageSize=50');
    expect(toProblemSearch(parseProblemSearch(new URLSearchParams())).toString()).toBe('');
  });

  it('maps to the API parameters without paging for the summary', () => {
    const q = parseProblemSearch(new URLSearchParams(`category=Seo&severity=Error,Warning&q=title`));
    expect(toApiFilters(q, false)).toEqual({ sources: 'Seo', severities: 'Error,Warning', search: 'title' });
    expect(toApiFilters(q)).toMatchObject({ page: 1, pageSize: 25, sort: '-severity' });
  });

  it('limits pages to the 10,000 offset cap', () => {
    expect(maxPage(1_000_000, 25)).toBe(401);
    expect(maxPage(0, 25)).toBe(1);
    expect(maxPage(30, 25)).toBe(2);
  });

  it('builds a problems link for other features', () => {
    expect(problemsPath()).toBe('/problems');
    expect(problemsPath({ websiteId: [GUID], category: ['Accessibility'] })).toBe(`/problems?websiteId=${encodeURIComponent(GUID)}&category=Accessibility`);
  });
});

describe('problem labels', () => {
  it('uses the agreed change-status wording', () => {
    expect(changeLabel('Unchanged')).toBe('Ongoing');
    expect(changeLabel('Baseline')).toBe('Found in first scan');
    expect(changeHelp('Resolved')).toBe('Not found in the latest scan');
  });

  it('turns rule tags into readable text', () => {
    expect(tagLabel('wcag:1.1.1')).toBe('WCAG 1.1.1');
    expect(tagLabel('level:A')).toBe('Level A');
  });
});
