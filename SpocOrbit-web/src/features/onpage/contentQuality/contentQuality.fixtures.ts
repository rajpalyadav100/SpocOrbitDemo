// DG-ON-006: fixtures in the real BE-ON-006 shapes (ContentAnalysisModels.cs), with the Figma values. Imported by tests only.
import type {
  CqAffectedPage, CqEvidence, CqHistoryEntry, CqIssue, CqIssueDetail, CqPageRow, CqSimilarityRow, CqSummary,
} from '../../../types/contentQuality';
import { AUDIT } from '../pageFacts/pageFacts.fixtures';

export { paged } from '../metadata/metadata.fixtures';

export const ISSUE = '55555555-5555-4555-8555-555555555555';
const PAGE_A = '44444444-4444-4444-8444-444444444444';
const PAGE_B = '66666666-6666-4666-8666-666666666666';

export const summary = (over: Partial<CqSummary> = {}): CqSummary => ({
  websiteId: '11111111-1111-4111-8111-111111111111', auditId: AUDIT, status: 'Completed', evaluatedAt: '2026-11-12T09:24:00Z',
  kpis: {
    // The backend omits unknown percent/change instead of sending null; the first card is that case.
    pagesAnalyzed: { value: 2348 },
    pagesWithMainContent: { value: 2074, percent: 88.4 },
    similarityCandidates: { value: 126, percent: 5.4, change: 12 },
    thinContentPages: { value: 98, percent: 4.2, change: -6 },
    pagesWithTargetContext: { value: 1842, percent: 78.5 },
    contentQualityScore: { value: 85, change: 4 },
  },
  categories: [
    { category: 'Content Quality', label: 'Thin Content', count: 98 },
    { category: 'Duplication & Similarity', label: 'Similar Content', count: 126 },
  ],
  distribution: [
    { quality: 'Good', pages: 1992, percentage: 85 },
    { quality: 'NeedsImprovement', pages: 258, percentage: 11 },
    { quality: 'Poor', pages: 98, percentage: 4 },
  ],
  insights: [
    { tone: 'success', text: '88.4% of pages have sufficient main content' },
    { tone: 'warning', text: '126 pages have similar content (candidates)' },
  ],
  rules: [{ ruleCode: 'CONTENT-002', ruleName: 'Similar Content (Candidate)' }],
  tabCounts: { issues: 368, pages: 2348, similarity: 126, recommendations: 12 },
  ...over,
});

export const issue = (over: Partial<CqIssue> = {}): CqIssue => ({
  id: ISSUE, ruleCode: 'CONTENT-002', ruleName: 'Similar Content (Candidate)', issueKind: 'SimilarContent', category: 'Duplication & Similarity', severity: 'Warning',
  affectedPages: 126, affectedPercentage: 5.4, status: 'Open', sampleEvidence: '82% similarity with /products/item-1',
  recommendation: 'Review and consolidate or make content unique', isGuidance: false, firstDetectedAt: '2026-11-12T09:24:00Z', lastDetectedAt: '2026-11-12T09:24:00Z', ...over,
});

export const pageRow = (over: Partial<CqPageRow> = {}): CqPageRow => ({
  crawlPageId: PAGE_A, url: 'https://demo.spocorbit.com/products/item-1', title: 'Product Item 1 | SpocOrbit', pageType: 'Product', wordCount: 1284,
  qualityScore: 91, issueCount: 2, status: 'Analyzed', lastCrawledAt: '2026-11-12T09:24:00Z', similarityGroupId: PAGE_B, ...over,
});

export const similarityRow = (over: Partial<CqSimilarityRow> = {}): CqSimilarityRow => ({
  primaryPageId: PAGE_A, primaryUrl: 'https://demo.spocorbit.com/products/item-1', similarPageId: PAGE_B, similarUrl: 'https://demo.spocorbit.com/products/item-2',
  score: 0.928, kind: 'Near', ...over,
});

export const affectedPage = (over: Partial<CqAffectedPage> = {}): CqAffectedPage => ({
  crawlPageId: PAGE_A, url: 'https://demo.spocorbit.com/products/item-1', title: 'Product Item 1 | SpocOrbit', pageType: 'Product', wordCount: 1284,
  lastCrawledAt: '2026-11-12T09:24:00Z', evidence: '92.8% similar to /products/item-2', similarity: 0.928, relatedUrl: 'https://demo.spocorbit.com/products/item-2', ...over,
});

export const detail = (over: Partial<CqIssueDetail> = {}): CqIssueDetail => ({
  issue: issue(), auditId: AUDIT, ruleVersion: 'v1.2.0', description: 'Pages with highly similar main content are potential duplicates.',
  recommendation: {
    ruleCode: 'CONTENT-002', ruleName: 'Similar Content (Candidate)', severity: 'Warning', affectedPages: 126,
    recommendation: 'Ensure each page provides unique, valuable content.', recommendedAction: 'Review 126 affected page(s): decide whether to consolidate.',
  },
  ...over,
});

export const evidence = (over: Partial<CqEvidence> = {}): CqEvidence => ({
  issueId: ISSUE, ruleCode: 'CONTENT-002', note: 'Evidence is a sample of the affected pages.',
  items: [{
    crawlPageId: PAGE_A, url: 'https://demo.spocorbit.com/products/item-1', evidence: '92.8% similar', similarity: 0.928,
    relatedUrl: 'https://demo.spocorbit.com/products/item-2', primarySample: 'SpocOrbit provides a comprehensive SEO audit platform',
    relatedSample: 'SpocOrbit offers a comprehensive SEO audit platform',
  }],
  ...over,
});

export const history = (): CqHistoryEntry[] => [{ auditId: AUDIT, evaluatedAt: '2026-11-12T10:00:00Z', affectedPages: 126, status: 'Open' }];
