// DG-ON-005: fixtures in the real BE-ON-005 shapes (MetadataAnalysisModels.cs), with the Figma values. Imported by tests only.
import type { MdAffectedPage, MdIssue, MdIssueDetail, MdPageRow, MdRecommendation, MdSummary } from '../../../types/metadataAnalysis';
import { AUDIT } from '../pageFacts/pageFacts.fixtures';

export const ISSUE = '55555555-5555-4555-8555-555555555555';

export const summary = (over: Partial<MdSummary> = {}): MdSummary => ({
  websiteId: '11111111-1111-4111-8111-111111111111', auditId: AUDIT, status: 'Completed', evaluatedAt: '2026-11-12T09:24:00Z', ruleSetVersion: '1.0.0',
  totalPagesAnalyzed: 2348, pagesNotAnalyzed: 0, pagesWithTitle: 2274, pagesWithMetaDescription: 2287, pagesWithH1: 2346, totalMetadataIssues: 182,
  totalHeadingIssues: 64,
  metadataIssuesByType: [
    { ruleCode: 'META-001', type: 'Missing Title', count: 92 },
    { ruleCode: 'META-002', type: 'Duplicate Title', count: 54 },
    { ruleCode: 'META-003', type: 'Missing Meta Description', count: 118 },
  ],
  headingStructure: { properSingleH1: 2282, multipleH1: 26, missingH1: 64, properSingleH1Percent: 97.2, multipleH1Percent: 1.1, missingH1Percent: 2.7 },
  keyInsights: { pagesWithTitlePercent: 96.9, pagesWithMetaDescriptionPercent: 97.4, pagesWithHeadingsPercent: 99.9, pagesMissingH1: 64, pagesWithMultipleH1: 26 },
  changes: { pagesAnalyzed: 16, metadataIssues: 8 },
  guidanceNote: 'Length ranges are guidance, not a ranking penalty.', ...over,
});

export const pageRow = (over: Partial<MdPageRow> = {}): MdPageRow => ({
  crawlPageId: '44444444-4444-4444-8444-444444444444', url: 'https://demo.spocorbit.com/products', title: 'SpocOrbit Products | SEO, Crawl & Audit',
  canonicalUrl: 'https://demo.spocorbit.com/products?canonical=1', indexability: 'Indexable', issueCount: 4, wordCount: 2106,
  lastCrawledAt: '2026-11-12T09:24:00Z', status: 'Analyzed', contentType: 'text/html', ...over,
});

export const issue = (over: Partial<MdIssue> = {}): MdIssue => ({
  id: ISSUE, ruleCode: 'META-003', ruleName: 'Missing Meta Description', issueType: 'Metadata', issueKind: 'MissingMetaDescription', category: 'Page Structure',
  severity: 'Error', affectedPages: 118, affectedPercentage: 5, status: 'Open', sampleEvidence: '118 page(s), e.g. /a: no meta description',
  recommendation: 'Add a unique meta description', isGuidance: false, firstDetectedAt: '2026-11-12T09:24:00Z', lastDetectedAt: '2026-11-12T09:24:00Z', ...over,
});

export const recommendation = (over: Partial<MdRecommendation> = {}): MdRecommendation => ({
  ruleCode: 'META-003', ruleName: 'Missing Meta Description', issueType: 'Metadata', severity: 'Error', affectedPages: 118,
  recommendation: 'Write a unique summary for each page.', lengthGuidance: null, recommendedAction: 'Update 118 affected page(s).', ...over,
});

export const affectedPage = (over: Partial<MdAffectedPage> = {}): MdAffectedPage => ({
  crawlPageId: '44444444-4444-4444-8444-444444444444', url: 'https://demo.spocorbit.com/products/item-1', title: 'Product Item 1 | SpocOrbit',
  indexability: 'Indexable', wordCount: 1284, lastCrawledAt: '2026-11-12T09:24:00Z', evidence: 'No meta description', actual: null, expected: 'A meta description', ...over,
});

export const detail = (over: Partial<MdIssueDetail> = {}): MdIssueDetail => ({
  issue: issue(), auditId: AUDIT, ruleVersion: '1.0.0', description: 'Pages without a meta description may reduce click-through rate.',
  example: { crawlPageId: '44444444-4444-4444-8444-444444444444', url: 'https://demo.spocorbit.com/products/item-1', title: 'Product Item 1 | SpocOrbit', actual: null, expected: 'A meta description', evidence: 'No meta description tag found', pageFactsReference: '/api/v1/x' },
  recommendation: recommendation({ lengthGuidance: 'Meta description guidance: 120-160 characters (guidance, not a ranking penalty).' }),
  history: [{ auditId: AUDIT, evaluatedAt: '2026-11-12T09:24:00Z', affectedPages: 118, status: 'Open' }], ...over,
});

export const paged = <T,>(items: T[], totalCount = items.length) => ({
  items, page: 1, pageSize: 10, totalCount, totalPages: Math.max(1, Math.ceil(totalCount / 10)),
});
