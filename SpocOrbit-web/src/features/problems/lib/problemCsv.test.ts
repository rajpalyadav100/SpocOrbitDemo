import { describe, it, expect } from 'vitest';
import { csvCell, problemsToCsv } from './problemCsv';
import type { Problem } from '../../../types/problems';

describe('problemCsv (FE-ON-016)', () => {
  it('quotes cells and neutralises spreadsheet formulas', () => {
    expect(csvCell('a,b')).toBe('"a,b"');
    expect(csvCell('say "hi"')).toBe('"say ""hi"""');
    expect(csvCell('=HYPERLINK("x")')).toBe('"\'=HYPERLINK(""x"")"');
  });

  it('writes a header plus one row per problem', () => {
    const p = {
      id: 'f1', source: 'Seo', websiteId: 'w1', websiteName: 'example.com', ruleCode: 'SEO_TITLE_MISSING', category: 'Content', severity: 'Error',
      url: 'https://example.com/a', description: '', status: 'Open', problemStatus: 'New', firstSeenAt: '2026-08-01T00:00:00Z', lastSeenAt: '2026-08-20T00:00:00Z',
    } as Problem;
    const lines = problemsToCsv([p], () => 'Missing title').split('\r\n');
    expect(lines).toHaveLength(2);
    expect(lines[1]).toContain('Missing title');
    expect(lines[1]).toContain('https://example.com/a');
  });
});
