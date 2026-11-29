// DG-ON-007: fixtures in the real BE-ON-007 shapes (LinksImagesModels.cs). Imported by tests only.
import type { LiAffectedPage, LiImageRow, LiIssue, LiIssueDetail, LiLinkRow, LiSummary } from '../../../types/linksImages';
import { AUDIT } from '../pageFacts/pageFacts.fixtures';

export { paged } from '../metadata/metadata.fixtures';

export const ISSUE = '55555555-5555-4555-8555-555555555555';
export const PAGE_A = '44444444-4444-4444-8444-444444444444';

export const summary = (over: Partial<LiSummary> = {}): LiSummary => ({
  websiteId: '11111111-1111-4111-8111-111111111111', auditId: AUDIT, status: 'Completed', evaluatedAt: '2026-11-12T09:24:00Z', ruleSetVersion: 'v1.0.0',
  totalInternalLinks: 18420, outgoingLinks: 3260, brokenInternalLinks: 42, redirectingInternalLinks: 118, orphanPageCandidates: 27, imagesAnalyzed: 9604, imageIssues: 311,
  linkIssueDistribution: [{ key: 'LINK-001', label: 'Broken Internal Link', count: 42 }, { key: 'LINK-002', label: 'Redirecting Internal Link', count: 118 }],
  internalLinkDistribution: [
    { key: 'linked', label: 'Linked Pages', count: 2200 },
    { key: 'low', label: 'Low Linked Pages', count: 121 },
    { key: 'orphan', label: 'Orphan Candidates', count: 27 },
  ],
  imageIssueDistribution: [{ key: 'IMG-001', label: 'Missing Alt Attribute', count: 180 }, { key: 'IMG-002', label: 'Large Image Payload', count: 96 }],
  keyInsights: [
    { tone: 'success', text: '93.7% of pages have internal links' },
    { tone: 'warning', text: '42 broken internal links were found' },
  ],
  coverage: { pagesDiscovered: 2400, pagesCrawled: 2348, pagesExtracted: 2348, coveragePercent: 97.8 },
  tabCounts: { linkIssues: 6, imageIssues: 4, internalLinks: 18420, images: 9604 },
  ...over,
});

export const issue = (over: Partial<LiIssue> = {}): LiIssue => ({
  id: ISSUE, ruleCode: 'LINK-001', ruleName: 'Broken Internal Link', type: 'Link', category: 'Internal Links', severity: 'Error', ruleVersion: 'v1.0.0',
  affectedPages: 42, occurrences: 57, status: 'Open', sampleEvidence: '/products -> /old-page returned 404', recommendation: 'Update or remove the broken link.',
  firstDetectedAt: '2026-11-01T09:24:00Z', lastDetectedAt: '2026-11-12T09:24:00Z', ...over,
});

export const linkRow = (over: Partial<LiLinkRow> = {}): LiLinkRow => ({
  id: 'l1', sourcePageId: PAGE_A, sourceUrl: 'https://demo.spocorbit.com/products', targetUrl: 'https://demo.spocorbit.com/old-page', targetPageId: null,
  linkType: 'Internal', anchorText: 'Old page', httpStatusCode: 404, isRedirect: false, isBroken: true, validationStatus: 'Checked', checkedAt: '2026-11-12T09:24:00Z',
  incomingLinkCount: 3, outgoingLinkCount: 12, ...over,
});

export const imageRow = (over: Partial<LiImageRow> = {}): LiImageRow => ({
  id: 'i1', pageId: PAGE_A, pageUrl: 'https://demo.spocorbit.com/products', imageUrl: 'https://demo.spocorbit.com/img/hero.png', altText: null, altStatus: 'Missing',
  naturalWidth: 1200, naturalHeight: 800, fileSizeBytes: 2097152, contentType: 'image/png', format: 'png', validationStatus: 'Available', ...over,
});

export const affectedPage = (over: Partial<LiAffectedPage> = {}): LiAffectedPage => ({
  crawlPageId: PAGE_A, url: 'https://demo.spocorbit.com/products', evidence: 'Link to /old-page returned 404', targetUrl: 'https://demo.spocorbit.com/old-page',
  httpStatus: 404, ...over,
});

export const detail = (over: Partial<LiIssueDetail> = {}): LiIssueDetail => ({
  issue: issue(), auditId: AUDIT, ruleVersion: 'v1.0.0', description: 'An internal link points to a URL that returns an error.',
  recommendation: 'Fix or remove the broken internal link.', recommendedAction: 'Point the link at a working page.', totalOccurrences: 57,
  affectedPages: [
    affectedPage({ anchorText: 'Old pricing', lastCrawledAt: '2026-11-12T09:30:00Z' }),
    affectedPage({ crawlPageId: '66666666-6666-4666-8666-666666666666', url: 'https://demo.spocorbit.com/about', httpStatus: 500 }),
  ],
  example: affectedPage(), evaluatedAt: '2026-11-12T09:24:00Z', coverage: summary().coverage,
  history: [{ auditId: AUDIT, evaluatedAt: '2026-11-12T09:24:00Z', affectedPages: 42, status: 'Open' }],
  ...over,
});
