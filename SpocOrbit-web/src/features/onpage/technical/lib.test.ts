import { describe, it, expect } from 'vitest';
import { canEditRules, categoryBars, formatBytes, severitySlices, toRuleSort } from './lib';

describe('technical SEO helpers (DG-ON-004)', () => {
  it('severity total is the sum of the displayed counts, with percentages of that total', () => {
    const { slices, total } = severitySlices({ errors: 286, warnings: 379, info: 478 });
    expect(total).toBe(1143);
    expect(slices.map((s) => [s.label, s.count, s.percent])).toEqual([['Errors', 286, '25.0%'], ['Warnings', 379, '33.2%'], ['Info', 478, '41.8%']]);
  });

  it('scales category bars to the largest category', () => {
    expect(categoryBars([{ category: 'A', count: 142 }, { category: 'B', count: 71 }]).map((b) => b.width)).toEqual([100, 50]);
    expect(categoryBars([])).toEqual([]);
  });

  it('maps the URL sort to API sorting and ignores unknown columns', () => {
    expect(toRuleSort('-affectedPages')).toEqual({ sortBy: 'affectedPages', sortDirection: 'desc' });
    expect(toRuleSort('ruleCode')).toEqual({ sortBy: 'ruleCode', sortDirection: 'asc' });
    expect(toRuleSort('evidence')).toEqual({});
  });

  it('formats bytes and checks who can edit rules', () => {
    expect(formatBytes(57549)).toBe('56.2 KB');
    expect(formatBytes(null)).toBe('—');
    expect(canEditRules(['Admin'])).toBe(true);
    expect(canEditRules(['Member'])).toBe(false);
  });
});
