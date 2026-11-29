import { describe, it, expect } from 'vitest';
import type { OprReportType } from '../../../types/onPageReport';
import { issueDistribution, msText, orNa, scoreBand, scoreTrendSeries, toRequest, validateForm, type FormState } from './lib';

const custom: OprReportType = { type: 'Custom', name: 'Custom Report', description: '', sections: ['summary', 'metadata'], defaultSections: [], formats: ['Pdf'] };
const ok: FormState = { name: 'Nov report', auditRunId: 'a1', reportType: 'Custom', sections: ['summary'], format: 'Pdf', severity: '', category: '' };

describe('onpage reports lib (DG-ON-014-F1)', () => {
  it('accepts a complete form', () => {
    expect(validateForm(ok, custom)).toEqual({});
  });

  it('requires a name, an audit run, a section for the Custom type, and a format the type supports', () => {
    const errors = validateForm({ ...ok, name: ' ', auditRunId: '', sections: [], format: 'Csv' }, custom);
    expect(Object.keys(errors).sort()).toEqual(['auditRunId', 'format', 'name', 'sections']);
  });

  it('sends the type id, default sections for a fixed type, and only the filters that are set', () => {
    const full: OprReportType = { type: 'FullOnPage', name: 'Full', description: '', sections: ['summary', 'metadata'], defaultSections: ['summary', 'metadata'], formats: ['Pdf'] };
    expect(toRequest('w1', { ...ok, reportType: 'FullOnPage', sections: [], severity: 'High' }, full))
      .toEqual({ websiteId: 'w1', auditRunId: 'a1', name: 'Nov report', reportType: 'FullOnPage', sections: ['summary', 'metadata'], format: 'Pdf', severity: 'High', category: undefined });
  });

  it('keeps a missing measurement unavailable instead of showing 0', () => {
    expect(orNa(null)).toBe('Unavailable');
    expect(msText(undefined)).toBe('Unavailable');
    expect(msText(0)).toBe('0 ms');
  });
});

// Design gap 4: report summary visuals.
describe('report summary visuals', () => {
  it('bands scores like the design and keeps a missing score apart', () => {
    expect([scoreBand(92), scoreBand(90), scoreBand(89.9), scoreBand(50), scoreBand(49), scoreBand(null)]).toEqual(['good', 'good', 'fair', 'fair', 'poor', 'na']);
  });

  it('gives each severity its share of all issues', () => {
    expect(issueDistribution({ critical: 6, high: 14, medium: 56, low: 52 }).map((p) => [p.key, p.percent])).toEqual([
      ['critical', 5], ['high', 11], ['medium', 44], ['low', 41],
    ]);
    expect(issueDistribution({ critical: 0, high: 0, medium: 0, low: 0 }).every((p) => p.percent === 0)).toBe(true);
  });

  it('builds one time-ordered series per device and skips missing scores', () => {
    const series = scoreTrendSeries([
      { auditId: 'a2', measuredAt: '2026-11-12T09:00:00Z', device: 'Mobile', averageScore: 80 },
      { auditId: 'a1', measuredAt: '2026-11-05T09:00:00Z', device: 'Mobile', averageScore: 70 },
      { auditId: 'a1', measuredAt: '2026-11-05T09:00:00Z', device: 'Desktop', averageScore: null },
    ]);
    expect(series).toHaveLength(1);
    expect(series[0].points.map((p) => p.score)).toEqual([70, 80]);
  });
});
