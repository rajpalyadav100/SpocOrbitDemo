// DG-ON-004: fixtures in the draft BE-ON-004 shapes (types/technicalSeo.ts). Imported by tests only; never by production components.
import type { PagedResult } from '../../../types';
import type { TechnicalFinding, TechnicalRule, TechnicalRun, TechnicalSummary, TechnicalTrendPoint } from '../../../types/technicalSeo';

export const summary = (over: Partial<TechnicalSummary> = {}): TechnicalSummary => ({
  auditId: '22222222-2222-4222-8222-222222222222', status: 'Completed', rulesEvaluated: 15, pagesAnalyzed: 2348,
  errors: 286, warnings: 379, info: 478, indexabilityScore: 83, changes: null,
  categories: [{ category: 'Indexability', count: 142 }, { category: 'Page Structure', count: 62 }],
  indexability: [
    { type: 'Indexable', pages: 2436, percentage: 85 }, { type: 'Noindex', pages: 214, percentage: 7.5 },
    { type: 'Nofollow', pages: 78, percentage: 2.7 }, { type: 'Other', pages: 136, percentage: 4.8 },
  ],
  ...over,
});

export const FINDING = 'f1a2b3c4-0000-4000-8000-000000000001';

export const finding = (over: Partial<TechnicalFinding> = {}): TechnicalFinding => ({
  id: FINDING, ruleCode: 'TECH-001', ruleName: 'Missing Page Title', category: 'Page Structure', severity: 'Error', affectedPages: 92, status: 'Open',
  evidence: '92 pages have no title tag', recommendation: 'Add a unique, descriptive title', ...over,
});

export const paged = <T,>(items: T[], totalCount = items.length): PagedResult<T> => ({
  items, page: 1, pageSize: 10, totalCount, totalPages: Math.max(1, Math.ceil(totalCount / 10)),
});

export const runs: TechnicalRun[] = [
  { auditId: '22222222-2222-4222-8222-222222222222', startedAt: '2026-11-12T09:24:00Z', completedAt: null, scope: 'Full Site', pages: 2817, issues: 1096, status: 'Running' },
  { auditId: '33333333-3333-4333-8333-333333333333', startedAt: '2026-11-05T10:11:00Z', completedAt: '2026-11-05T10:46:00Z', scope: 'Full Site', pages: 2701, issues: 1062, status: 'Completed' },
];

export const trends: TechnicalTrendPoint[] = [
  { auditId: '33333333-3333-4333-8333-333333333333', at: '2026-11-05T10:46:00Z', totalIssues: 1062, errors: 270 },
  { auditId: '22222222-2222-4222-8222-222222222222', at: '2026-11-12T10:00:00Z', totalIssues: 1143, errors: 286 },
];

export const rule = (over: Partial<TechnicalRule> = {}): TechnicalRule => ({
  code: 'TECH-001', name: 'Missing Page Title', category: 'Page Structure', defaultSeverity: 'Error', currentSeverity: 'Error', version: '1.0.0', enabled: true, ...over,
});
